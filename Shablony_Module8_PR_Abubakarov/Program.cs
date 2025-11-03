using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ReportsAndLogisticsDemo
{
    public interface IReport
    {
        string Generate();
    }

    public interface IReportDataProvider
    {
        List<Dictionary<string, object>> GetData();
        void SetData(List<Dictionary<string, object>> data);
    }

    public class SalesReport : IReport, IReportDataProvider
    {
        private List<Dictionary<string, object>> _data;

        public SalesReport()
        {
            _data = GenerateFakeSales();
        }

        private List<Dictionary<string, object>> GenerateFakeSales()
        {
            var rnd = new Random(42);
            var list = new List<Dictionary<string, object>>();
            for (int i = 1; i <= 15; i++)
            {
                var date = DateTime.Today.AddDays(-rnd.Next(0, 120));
                var amount = Math.Round(rnd.NextDouble() * 1000 + 50, 2);
                list.Add(new Dictionary<string, object>
                {
                    ["OrderId"] = $"S{i:000}",
                    ["Date"] = date,
                    ["Amount"] = amount,
                    ["Customer"] = $"Customer_{rnd.Next(1, 8)}",
                    ["ItemCount"] = rnd.Next(1, 6)
                });
            }
            return list;
        }

        public string Generate()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Sales Report");
            sb.AppendLine("OrderId | Date | Amount | Customer | ItemCount");
            foreach (var row in _data.OrderBy(r => ((DateTime)r["Date"])))
            {
                sb.AppendLine($"{row["OrderId"]} | {((DateTime)row["Date"]).ToString("yyyy-MM-dd")} | {row["Amount"]} | {row["Customer"]} | {row["ItemCount"]}");
            }
            return sb.ToString();
        }

        public List<Dictionary<string, object>> GetData() => _data;
        public void SetData(List<Dictionary<string, object>> data) => _data = data;
    }

    public class UserReport : IReport, IReportDataProvider
    {
        private List<Dictionary<string, object>> _data;

        public UserReport()
        {
            _data = GenerateFakeUsers();
        }

        private List<Dictionary<string, object>> GenerateFakeUsers()
        {
            var list = new List<Dictionary<string, object>>();
            var rnd = new Random(123);
            var roles = new[] { "Buyer", "Seller", "Admin" };
            var countries = new[] { "KZ", "RU", "US", "DE" };
            for (int i = 1; i <= 12; i++)
            {
                list.Add(new Dictionary<string, object>
                {
                    ["UserId"] = $"U{i:000}",
                    ["Name"] = $"User_{i}",
                    ["RegisteredAt"] = DateTime.Today.AddDays(-rnd.Next(0, 1000)),
                    ["Country"] = countries[rnd.Next(countries.Length)],
                    ["Role"] = roles[rnd.Next(roles.Length)],
                    ["OrdersCount"] = rnd.Next(0, 50)
                });
            }
            return list;
        }

        public string Generate()
        {
            var sb = new StringBuilder();
            sb.AppendLine("User Report");
            sb.AppendLine("UserId | Name | RegisteredAt | Country | Role | OrdersCount");
            foreach (var row in _data.OrderBy(r => ((DateTime)r["RegisteredAt"])))
            {
                sb.AppendLine($"{row["UserId"]} | {row["Name"]} | {((DateTime)row["RegisteredAt"]).ToString("yyyy-MM-dd")} | {row["Country"]} | {row["Role"]} | {row["OrdersCount"]}");
            }
            return sb.ToString();
        }

        public List<Dictionary<string, object>> GetData() => _data;
        public void SetData(List<Dictionary<string, object>> data) => _data = data;
    }

    public abstract class ReportDecorator : IReport, IReportDataProvider
    {
        protected IReport _inner;
        public ReportDecorator(IReport inner)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        }

        public virtual string Generate() => _inner.Generate();

        public virtual List<Dictionary<string, object>> GetData()
        {
            if (_inner is IReportDataProvider provider)
                return provider.GetData();
            else
                return new List<Dictionary<string, object>>();
        }

        public virtual void SetData(List<Dictionary<string, object>> data)
        {
            if (_inner is IReportDataProvider provider)
                provider.SetData(data);
            else
                throw new InvalidOperationException("Inner report does not support data provider.");
        }
    }

    public class DateFilterDecorator : ReportDecorator
    {
        private DateTime _from;
        private DateTime _to;
        private string _dateField;

        public DateFilterDecorator(IReport inner, DateTime from, DateTime to, string dateField = "Date") : base(inner)
        {
            _from = from.Date;
            _to = to.Date;
            _dateField = dateField;
        }

        public override string Generate()
        {
            var data = GetData();
            var filtered = data.Where(row =>
            {
                if (!row.ContainsKey(_dateField)) return false;
                if (!(row[_dateField] is DateTime dt)) return false;
                return dt.Date >= _from && dt.Date <= _to;
            }).ToList();

            SetData(filtered);

            return _inner.Generate();
        }
    }

    public class SortingDecorator : ReportDecorator
    {
        private string _field;
        private bool _descending;

        public SortingDecorator(IReport inner, string field, bool descending = false) : base(inner)
        {
            _field = field;
            _descending = descending;
        }

        public override string Generate()
        {
            var data = GetData();
            if (data.Count == 0 || !data.First().ContainsKey(_field))
            {
                return _inner.Generate();
            }

            IOrderedEnumerable<Dictionary<string, object>> ordered;
            var firstVal = data.Select(d => d[_field]).FirstOrDefault(v => v != null);
            if (firstVal is DateTime)
            {
                ordered = _descending
                    ? data.OrderByDescending(r => (DateTime)r[_field])
                    : data.OrderBy(r => (DateTime)r[_field]);
            }
            else if (firstVal is IComparable)
            {
                ordered = _descending
                    ? data.OrderByDescending(r => (IComparable)r[_field])
                    : data.OrderBy(r => (IComparable)r[_field]);
            }
            else
            {
                ordered = _descending
                    ? data.OrderByDescending(r => r[_field]?.ToString())
                    : data.OrderBy(r => r[_field]?.ToString());
            }

            var sorted = ordered.ToList();
            SetData(sorted);
            return _inner.Generate();
        }
    }

    public class CsvExportDecorator : ReportDecorator
    {
        private string _separator;
        public CsvExportDecorator(IReport inner, string separator = ",") : base(inner)
        {
            _separator = separator;
        }

        public override string Generate()
        {
            var data = GetData();
            if (data == null || data.Count == 0)
            {
                return "CSV Export: нет данных";
            }

            var headers = data.First().Keys.ToList();
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(_separator, headers));

            foreach (var row in data)
            {
                var values = headers.Select(h => EscapeCsv(row.ContainsKey(h) && row[h] != null ? row[h].ToString() : ""));
                sb.AppendLine(string.Join(_separator, values));
            }

            return sb.ToString();

            string EscapeCsv(string s)
            {
                if (s.Contains(_separator) || s.Contains("\"") || s.Contains("\n"))
                {
                    return $"\"{s.Replace("\"", "\"\"")}\"";
                }
                return s;
            }
        }
    }

    public class PdfExportDecorator : ReportDecorator
    {
        private string _title;
        public PdfExportDecorator(IReport inner, string title = "PDF Report") : base(inner)
        {
            _title = title;
        }

        public override string Generate()
        {
            var data = GetData();
            var sb = new StringBuilder();
            sb.AppendLine($"=== {_title} ===");
            if (data == null || data.Count == 0)
            {
                sb.AppendLine("Нет данных для PDF");
                return sb.ToString();
            }

            var headers = data.First().Keys.ToList();

            var colWidths = headers.ToDictionary(h => h, h => Math.Max(h.Length, data.Max(r => r[h]?.ToString().Length ?? 0)));
            sb.AppendLine(string.Join(" | ", headers.Select(h => h.PadRight(colWidths[h]))));
            sb.AppendLine(string.Join("-+-", headers.Select(h => new string('-', colWidths[h]))));
            foreach (var row in data)
            {
                sb.AppendLine(string.Join(" | ", headers.Select(h => (row[h]?.ToString() ?? "").PadRight(colWidths[h]))));
            }

            sb.AppendLine("=== Конец PDF ===");

            return sb.ToString();
        }
    }

    public class MinAmountFilterDecorator : ReportDecorator
    {
        private double _minAmount;
        private string _amountField;

        public MinAmountFilterDecorator(IReport inner, double minAmount, string amountField = "Amount") : base(inner)
        {
            _minAmount = minAmount;
            _amountField = amountField;
        }

        public override string Generate()
        {
            var data = GetData();
            var filtered = data.Where(row =>
            {
                if (!row.ContainsKey(_amountField)) return false;
                try
                {
                    var val = Convert.ToDouble(row[_amountField], CultureInfo.InvariantCulture);
                    return val >= _minAmount;
                }
                catch
                {
                    return false;
                }
            }).ToList();

            SetData(filtered);
            return _inner.Generate();
        }
    }

    public class UserCharacteristicFilterDecorator : ReportDecorator
    {
        private string _field;
        private object _value;

        public UserCharacteristicFilterDecorator(IReport inner, string field, object value) : base(inner)
        {
            _field = field;
            _value = value;
        }

        public override string Generate()
        {
            var data = GetData();
            var filtered = data.Where(row =>
            {
                if (!row.ContainsKey(_field)) return false;
                return row[_field]?.ToString() == _value?.ToString();
            }).ToList();

            SetData(filtered);
            return _inner.Generate();
        }
    }

    public static class ReportDecoratorBuilder
    {
        public static IReport ApplyDecorators(IReport baseReport, IEnumerable<string> specs)
        {
            IReport current = baseReport;
            foreach (var raw in specs)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var parts = raw.Split(':', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).ToArray();
                var key = parts[0].ToLowerInvariant();
                switch (key)
                {
                    case "date":
                        if (parts.Length >= 3 &&
                            DateTime.TryParse(parts[1], out var from) &&
                            DateTime.TryParse(parts[2], out var to))
                        {
                            var dateField = parts.Length >= 4 ? parts[3] : "Date";
                            current = new DateFilterDecorator(current, from, to, dateField);
                        }
                        break;
                    case "sort":
                        if (parts.Length >= 2)
                        {
                            var field = parts[1];
                            var desc = parts.Length >= 3 && parts[2].ToLowerInvariant() == "desc";
                            current = new SortingDecorator(current, field, desc);
                        }
                        break;
                    case "csv":
                        current = new CsvExportDecorator(current);
                        break;
                    case "pdf":
                        var title = parts.Length >= 2 ? parts[1] : "PDF Report";
                        current = new PdfExportDecorator(current, title);
                        break;
                    case "minamount":
                        if (parts.Length >= 2 && double.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var minA))
                        {
                            current = new MinAmountFilterDecorator(current, minA, "Amount");
                        }
                        break;
                    case "userfield":
                        if (parts.Length >= 3)
                        {
                            current = new UserCharacteristicFilterDecorator(current, parts[1], parts[2]);
                        }
                        break;
                    default:
                        break;
                }
            }
            return current;
        }
    }

    public interface IInternalDeliveryService
    {
        bool DeliverOrder(string orderId);

        string GetDeliveryStatus(string orderId);

        double EstimateCost(string orderId, double weightKg = 1.0, double distanceKm = 10.0);
    }

    public class InternalDeliveryService : IInternalDeliveryService
    {
        private readonly Dictionary<string, string> _statuses = new();

        public bool DeliverOrder(string orderId)
        {
            _statuses[orderId] = "InTransit (Internal)";
            Console.WriteLine($"[InternalDelivery] Начата внутренняя доставка заказа {orderId}.");
            return true;
        }

        public string GetDeliveryStatus(string orderId)
        {
            if (_statuses.TryGetValue(orderId, out var s))
                return s;
            return "NotFound (Internal)";
        }

        public double EstimateCost(string orderId, double weightKg = 1.0, double distanceKm = 10.0)
        {
            double cost = 5.0 + weightKg * 1.5 + distanceKm * 0.2;
            return Math.Round(cost, 2);
        }
    }

    public class ExternalLogisticsServiceA
    {
        public int ShipItem(int itemId)
        {
            Console.WriteLine($"[ExternalA] ShipItem вызван для itemId={itemId}");
            return new Random().Next(1000, 9999);
        }

        public string TrackShipment(int shipmentId)
        {
            var statuses = new[] { "Prepared", "Shipped", "InTransit", "Delivered" };
            return statuses[shipmentId % statuses.Length] + " (ExternalA)";
        }

        public double CalculateShippingCost(int itemId, double weightKg, double distanceKm)
        {
            return 10 + weightKg * 2 + distanceKm * 0.3;
        }
    }

    public class ExternalLogisticsServiceB
    {
        public string SendPackage(string packageInfo)
        {
            Console.WriteLine($"[ExternalB] SendPackage: {packageInfo}");
            return "TRK-" + new Random().Next(10000, 99999);
        }

        public string CheckPackageStatus(string trackingCode)
        {
            var statuses = new[] { "Received", "InTransit", "ArrivedAtHub", "Delivered" };
            return statuses[trackingCode.Length % statuses.Length] + " (ExternalB)";
        }

        public decimal GetPriceEstimate(string packageInfo, decimal weightKg, decimal distanceKm)
        {
            return 8 + weightKg * 1.8m + distanceKm * 0.25m;
        }
    }

    public class ExternalLogisticsServiceC
    {
        public bool StartDelivery(Guid requestId, string details)
        {
            Console.WriteLine($"[ExternalC] StartDelivery requestId={requestId}: {details}");
            return true;
        }

        public (string status, double cost) Query(Guid requestId)
        {
            var statuses = new[] { "queued", "dispatched", "delivered" };
            var idx = requestId.ToString().GetHashCode() % statuses.Length;
            return (statuses[Math.Abs(idx) % statuses.Length] + " (ExternalC)", 12.34);
        }
    }

    public class LogisticsAdapterA : IInternalDeliveryService
    {
        private readonly ExternalLogisticsServiceA _serviceA;
        private readonly Dictionary<string, int> _mapOrderToShipment = new();

        public LogisticsAdapterA(ExternalLogisticsServiceA serviceA)
        {
            _serviceA = serviceA;
        }

        public bool DeliverOrder(string orderId)
        {
            try
            {
                int itemId = ExtractTrailingInt(orderId);
                int shipmentId = _serviceA.ShipItem(itemId);
                _mapOrderToShipment[orderId] = shipmentId;
                Console.WriteLine($"[AdapterA] Заказ {orderId} отправлен через ExternalA, shipmentId={shipmentId}");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AdapterA][Error] Ошибка при доставке заказа {orderId}: {ex.Message}");
                return false;
            }
        }

        public string GetDeliveryStatus(string orderId)
        {
            try
            {
                if (!_mapOrderToShipment.ContainsKey(orderId)) return "NotFound (AdapterA)";
                int shipmentId = _mapOrderToShipment[orderId];
                return _serviceA.TrackShipment(shipmentId);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AdapterA][Error] Ошибка при получении статуса {orderId}: {ex.Message}");
                return "Error";
            }
        }

        public double EstimateCost(string orderId, double weightKg = 1.0, double distanceKm = 10.0)
        {
            try
            {
                int itemId = ExtractTrailingInt(orderId);
                double cost = _serviceA.CalculateShippingCost(itemId, weightKg, distanceKm);
                return Math.Round(cost, 2);
            }
            catch
            {
                return double.PositiveInfinity;
            }
        }

        private int ExtractTrailingInt(string s)
        {
            var digits = new string(s.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
            if (!string.IsNullOrEmpty(digits) && int.TryParse(digits, out var v)) return v;
            return Math.Abs(s.GetHashCode()) % 1000;
        }
    }

    public class LogisticsAdapterB : IInternalDeliveryService
    {
        private readonly ExternalLogisticsServiceB _serviceB;
        private readonly Dictionary<string, string> _orderToTracking = new();

        public LogisticsAdapterB(ExternalLogisticsServiceB serviceB)
        {
            _serviceB = serviceB;
        }

        public bool DeliverOrder(string orderId)
        {
            try
            {
                var packageInfo = $"Order:{orderId};Date:{DateTime.UtcNow}";
                string tracking = _serviceB.SendPackage(packageInfo);
                _orderToTracking[orderId] = tracking;
                Console.WriteLine($"[AdapterB] Заказ {orderId} отправлен через ExternalB, tracking={tracking}");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AdapterB][Error] {ex.Message}");
                return false;
            }
        }

        public string GetDeliveryStatus(string orderId)
        {
            try
            {
                if (!_orderToTracking.ContainsKey(orderId)) return "NotFound (AdapterB)";
                var tracking = _orderToTracking[orderId];
                return _serviceB.CheckPackageStatus(tracking);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AdapterB][Error] {ex.Message}");
                return "Error";
            }
        }

        public double EstimateCost(string orderId, double weightKg = 1.0, double distanceKm = 10.0)
        {
            try
            {
                var price = _serviceB.GetPriceEstimate($"Order:{orderId}", (decimal)weightKg, (decimal)distanceKm);
                return Math.Round((double)price, 2);
            }
            catch
            {
                return double.PositiveInfinity;
            }
        }
    }

    public class LogisticsAdapterC : IInternalDeliveryService
    {
        private readonly ExternalLogisticsServiceC _serviceC;
        private readonly Dictionary<string, Guid> _orderToRequest = new();

        public LogisticsAdapterC(ExternalLogisticsServiceC serviceC)
        {
            _serviceC = serviceC;
        }

        public bool DeliverOrder(string orderId)
        {
            try
            {
                var requestId = Guid.NewGuid();
                var details = $"Order:{orderId};RequestedAt:{DateTime.UtcNow}";
                var ok = _serviceC.StartDelivery(requestId, details);
                if (ok) _orderToRequest[orderId] = requestId;
                Console.WriteLine($"[AdapterC] Заказ {orderId} отправлен через ExternalC, requestId={requestId}");
                return ok;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AdapterC][Error] {ex.Message}");
                return false;
            }
        }

        public string GetDeliveryStatus(string orderId)
        {
            try
            {
                if (!_orderToRequest.ContainsKey(orderId)) return "NotFound (AdapterC)";
                var requestId = _orderToRequest[orderId];
                var result = _serviceC.Query(requestId);
                return $"{result.status}";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AdapterC][Error] {ex.Message}");
                return "Error";
            }
        }

        public double EstimateCost(string orderId, double weightKg = 1.0, double distanceKm = 10.0)
        {
            try
            {
                if (_orderToRequest.TryGetValue(orderId, out var requestId))
                {
                    var result = _serviceC.Query(requestId);
                    return Math.Round(result.cost, 2);
                }
                return 15.0 + weightKg * 2.2 + distanceKm * 0.35;
            }
            catch
            {
                return double.PositiveInfinity;
            }
        }
    }

    public static class DeliveryServiceFactory
    {
        public static IInternalDeliveryService GetService(string type)
        {
            switch (type?.ToLowerInvariant())
            {
                case "internal":
                    return new InternalDeliveryService();
                case "externala":
                case "external_a":
                case "a":
                    return new LogisticsAdapterA(new ExternalLogisticsServiceA());
                case "externalb":
                case "external_b":
                case "b":
                    return new LogisticsAdapterB(new ExternalLogisticsServiceB());
                case "externalc":
                case "external_c":
                case "c":
                    return new LogisticsAdapterC(new ExternalLogisticsServiceC());
                default:
                    throw new ArgumentException($"Неизвестный тип службы доставки: {type}");
            }
        }
    }


    class Program
    {
        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            DemoReports();
            Console.WriteLine(new string('-', 80));
            DemoLogistics();
        }

        static void DemoReports()
        {
            IReport baseSales = new SalesReport();
            var specs1 = new[] {
                "date:2025-01-01:2025-12-31:Date", 
                "minamount:100",
                "sort:Amount:desc",
                "csv"
            };

            var decoratedSales1 = ReportDecoratorBuilder.ApplyDecorators(baseSales, specs1);
            var output1 = decoratedSales1.Generate();
            Console.WriteLine("SalesReport с декораторами (date, minamount, sort desc, csv):");
            Console.WriteLine(output1);
            Console.WriteLine();

            IReport baseSales2 = new SalesReport();
            var from = DateTime.Today.AddDays(-60);
            var to = DateTime.Today;
            var specs2 = new[] {
                $"date:{from:yyyy-MM-dd}:{to:yyyy-MM-dd}:Date",
                "sort:Date:asc",
                "pdf:Sales Last 60 Days"
            };
            var decoratedSales2 = ReportDecoratorBuilder.ApplyDecorators(baseSales2, specs2);
            var output2 = decoratedSales2.Generate();
            Console.WriteLine("SalesReport (последние 60 дней, pdf):");
            Console.WriteLine(output2);
            Console.WriteLine();

            IReport baseUsers = new UserReport();
            var specs3 = new[] {
                "userfield:Role:Buyer",
                "csv"
            };
            var decoratedUsers = ReportDecoratorBuilder.ApplyDecorators(baseUsers, specs3);
            var output3 = decoratedUsers.Generate();
            Console.WriteLine("UserReport (только Role=Buyer, csv):");
            Console.WriteLine(output3);
            Console.WriteLine();

            IReport baseUsers2 = new UserReport();
            var specs4 = new[] {
                "userfield:Country:RU",
                "pdf:Users from RU"
            };
            var decoratedUsers2 = ReportDecoratorBuilder.ApplyDecorators(baseUsers2, specs4);
            var output4 = decoratedUsers2.Generate();
            Console.WriteLine("UserReport (Country=RU, pdf):");
            Console.WriteLine(output4);
            Console.WriteLine();
        }

        static void DemoLogistics()
        {
            var internalService = DeliveryServiceFactory.GetService("internal");
            string order1 = "ORD-1001";
            Console.WriteLine();
            Console.WriteLine($"Используем внутреннюю службу для заказа {order1}");
            internalService.DeliverOrder(order1);
            Console.WriteLine($"Статус: {internalService.GetDeliveryStatus(order1)}");
            Console.WriteLine($"Оценочная стоимость: {internalService.EstimateCost(order1, 2.5, 50)}");

            var serviceA = DeliveryServiceFactory.GetService("externala");
            string order2 = "S-42"; 
            Console.WriteLine();
            Console.WriteLine($"Используем ExternalA для заказа {order2}");
            serviceA.DeliverOrder(order2);
            Console.WriteLine($"Статус: {serviceA.GetDeliveryStatus(order2)}");
            Console.WriteLine($"Оценочная стоимость: {serviceA.EstimateCost(order2, 3.0, 120)}");

            var serviceB = DeliveryServiceFactory.GetService("externalb");
            string order3 = "B-700";
            Console.WriteLine();
            Console.WriteLine($"Используем ExternalB для заказа {order3}");
            serviceB.DeliverOrder(order3);
            Console.WriteLine($"Статус: {serviceB.GetDeliveryStatus(order3)}");
            Console.WriteLine($"Оценочная стоимость: {serviceB.EstimateCost(order3, 1.2, 20)}");

            var serviceC = DeliveryServiceFactory.GetService("externalc");
            string order4 = "C-9999";
            Console.WriteLine();
            Console.WriteLine($"Используем ExternalC для заказа {order4}");
            serviceC.DeliverOrder(order4);
            Console.WriteLine($"Статус: {serviceC.GetDeliveryStatus(order4)}");
            Console.WriteLine($"Оценочная стоимость: {serviceC.EstimateCost(order4, 5.0, 300)}");
        }
    }
}
