using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Bills;
using MDMS.Application.UseCases.Payments;
using MDMS.Domain.Common;
using MDMS.Domain.Configuration;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Tests.UseCases.Bills;

public sealed class BillingAndPaymentTests
{
    [Theory]
    [InlineData(0, 5250)]
    [InlineData(100, 42000)]
    [InlineData(101, 42504)]
    [InlineData(200, 92400)]
    [InlineData(201, 93030)]
    [InlineData(256, 127680)]
    public async Task GenerateBill_AppliesProgressiveTariff(int units, int expectedPaise)
    {
        var (service, db, request) = CreateBillingScenario(units);

        var result = await service.GenerateBillAsync(request);

        Assert.Equal((decimal)units, result.Units);
        Assert.Equal(expectedPaise / 100m, result.Amount);
        Assert.Equal(new DateOnly(result.GeneratedDate.Year, result.GeneratedDate.Month, 12).AddMonths(1), result.DueDate);
        Assert.Equal(BillStatus.Pending, Assert.Single(db.Bills).Status);
        Assert.Equal(result.Amount, Assert.Single(db.Bills).Amount);
        var tariff = Assert.IsType<BillTariffBreakdownDto>(result.TariffBreakdown);
        Assert.Equal(new[] { 3.50m, 4.80m, 6.00m }, tariff.Slabs.Select(slab => slab.RatePerKwh));
        Assert.Equal((decimal)units, tariff.Slabs.Sum(slab => slab.Units));
        var progressiveTariff = new ProgressiveTariff(CreateTariff());
        var dailyCosts = progressiveTariff.DailyBillCost(0m, Math.Min(units, 100m))
            + progressiveTariff.DailyBillCost(Math.Min(units, 100m), Math.Min(units, 200m))
            + progressiveTariff.DailyBillCost(Math.Min(units, 200m), units);
        Assert.Equal(result.Amount, dailyCosts);
        var stored = await new BillReadService(db, new QueryExecutor()).GetBillByIdAsync(result.Id);
        Assert.Equal(tariff.Slabs.ToArray(), stored?.TariffBreakdown?.Slabs.ToArray());
    }

    [Fact]
    public async Task ReadHistoricalBill_ProvidesReferenceRatesWithoutChangingAmount()
    {
        var bill = new Bill { Meter = new Meter(), User = new User(), Units = 256m, Amount = 1280m };
        var service = new BillReadService(new BillingDatabase(bill), new QueryExecutor(), CreateTariff());

        var result = Assert.IsType<BillDetailsDto>(await service.GetBillByIdAsync(bill.Id));
        var tariff = Assert.IsType<BillTariffBreakdownDto>(result.TariffBreakdown);

        Assert.Equal(1280m, result.Amount);
        Assert.True(tariff.IsReference);
        Assert.Equal(new[] { 3.50m, 4.80m, 6.00m }, tariff.Slabs.Select(slab => slab.RatePerKwh));
        Assert.Null(bill.TariffBreakdownJson);
    }

    [Fact]
    public async Task GenerateBill_RejectsAnotherBillForTheSameMeterAndMonth()
    {
        var (service, db, request) = CreateBillingScenario(100);
        var first = await service.GenerateBillAsync(request);

        var error = await Assert.ThrowsAsync<DomainValidationException>(() => service.GenerateBillAsync(request));

        Assert.Contains("billingMonth", error.Errors.Keys);
        var bill = Assert.Single(db.Bills);
        Assert.Equal(first.Id, bill.Id);
        Assert.Equal(request.MeterId, bill.MeterId);
        Assert.Equal(request.BillingMonth, bill.BillingMonth);
    }

    [Fact]
    public async Task GenerateBill_NotifiesOnce_AndDuplicateGenerationDoesNotResend()
    {
        var notifications = new RecordingNotificationService();
        var (service, _, request) = CreateBillingScenario(100, notifications);

        await service.GenerateBillAsync(request);
        await Assert.ThrowsAsync<DomainValidationException>(() => service.GenerateBillAsync(request));

        var notification = Assert.Single(notifications.Requests);
        Assert.Equal(NotificationEvent.BillGenerated, notification.Event);
        Assert.Equal("Bill", notification.ReferenceType);
        Assert.Contains("2026-12", notification.Body);
    }

    [Theory]
    [InlineData(0, 127680)]
    [InlineData(1, 130180)]
    [InlineData(90, 130180)]
    public async Task Checkout_ChargesOneFlatLateFeeOnlyAfterTheDueDate(int daysOverdue, int expectedPaise)
    {
        var bill = new Bill
        {
            UserId = Guid.NewGuid(),
            Status = BillStatus.Overdue,
            DueDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-daysOverdue),
            Units = 256m,
            Amount = 1276.80m
        };
        var (service, db) = CreatePaymentScenario(bill);

        var order = await service.CreateRazorpayOrderAsync(bill.Id, new(Guid.NewGuid()));

        Assert.Equal((long)expectedPaise, order.AmountPaise);
        Assert.Equal(expectedPaise / 100m, Assert.Single(db.PaymentTransactions).Amount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Checkout_RejectsPendingOrdersWithThePreviousPercentageFee(bool reuseRequestKey)
    {
        var bill = CreateUnpaidBill();
        bill.DueDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        var previousOrder = new PaymentTransaction
        {
            BillId = bill.Id,
            UserId = bill.UserId,
            IdempotencyKey = Guid.NewGuid(),
            GatewayOrderId = "order_previous",
            BillAmount = bill.Amount,
            LateFee = 21m,
            Amount = bill.Amount + 21m,
            Status = PaymentStatus.Pending
        };
        var db = new BillingDatabase(bill, previousOrder);
        var service = new PaymentService(db, new QueryExecutor(), new CurrentUser(bill.UserId, UserRole.EndUser),
            new FakeRazorpayGateway("captured"), CreateTariff());

        var requestKey = reuseRequestKey ? previousOrder.IdempotencyKey : Guid.NewGuid();
        var error = await Assert.ThrowsAsync<DomainValidationException>(() =>
            service.CreateRazorpayOrderAsync(bill.Id, new(requestKey)));

        Assert.Contains("outdated", error.Message);
        var stored = Assert.Single(db.PaymentTransactions);
        Assert.Equal(PaymentStatus.Pending, stored.Status);
        Assert.Equal(21m, stored.LateFee);
    }

    [Fact]
    public async Task Checkout_DoesNotCaptureAnAuthorizationWithThePreviousPercentageFee()
    {
        var bill = CreateUnpaidBill();
        bill.DueDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        var db = new BillingDatabase(bill);
        var gateway = new FakeRazorpayGateway("authorized");
        var currentUser = new CurrentUser(bill.UserId, UserRole.EndUser);
        var previousTariff = CreateTariff();
        previousTariff.LateFee = 21m;
        var previousService = new PaymentService(db, new QueryExecutor(), currentUser, gateway, previousTariff);
        var order = await previousService.CreateRazorpayOrderAsync(bill.Id, new(Guid.NewGuid()));
        var currentService = new PaymentService(db, new QueryExecutor(), currentUser, gateway, CreateTariff());

        var error = await Assert.ThrowsAsync<DomainValidationException>(() =>
            currentService.VerifyRazorpayPaymentAsync(new(order.OrderId, "pay_test", "test_signature")));

        Assert.Contains("outdated", error.Message);
        Assert.Equal(PaymentStatus.Pending, Assert.Single(db.PaymentTransactions).Status);
        Assert.Equal(BillStatus.Unpaid, bill.Status);
    }

    [Fact]
    public async Task MockPayment_SuccessPaysBill_AndRejectsSecondPayment()
    {
        var bill = CreateUnpaidBill();
        var (service, db) = CreatePaymentScenario(bill);

        var order = await service.CreateRazorpayOrderAsync(bill.Id, new(Guid.NewGuid()));
        var result = await service.VerifyRazorpayPaymentAsync(new(order.OrderId, "pay_test", "test_signature"));
        var error = await Assert.ThrowsAsync<DomainValidationException>(() =>
            service.CreateRazorpayOrderAsync(bill.Id, new(Guid.NewGuid())));

        Assert.Equal(PaymentStatus.Succeeded, result.Transaction.Status);
        Assert.Equal(420m, result.Transaction.Amount);
        Assert.Equal("This bill has already been paid.", error.Message);
        var storedBill = Assert.Single(db.Bills);
        Assert.Equal(BillStatus.Paid, storedBill.Status);
        Assert.Equal(DateOnly.FromDateTime(result.Transaction.ProcessedAtUtc.UtcDateTime), storedBill.PaidDate);
        Assert.Equal(result.Transaction.Id, Assert.Single(db.PaymentTransactions).Id);
    }

    [Fact]
    public async Task MockPayment_FailureRecordsTransactionAndKeepsBillUnpaid()
    {
        var bill = CreateUnpaidBill();
        var (service, db) = CreatePaymentScenario(bill, paymentStatus: "failed");

        var order = await service.CreateRazorpayOrderAsync(bill.Id, new(Guid.NewGuid()));
        var result = await service.RecordRazorpayFailureAsync(new(order.OrderId, "pay_test"));

        Assert.Equal(PaymentStatus.Failed, result.Transaction.Status);
        var storedBill = Assert.Single(db.Bills);
        Assert.Equal(BillStatus.Unpaid, storedBill.Status);
        Assert.Null(storedBill.PaidDate);
        var transaction = Assert.Single(db.PaymentTransactions);
        Assert.Equal(PaymentStatus.Failed, transaction.Status);
        Assert.False(string.IsNullOrWhiteSpace(transaction.FailureReason));
    }

    [Fact]
    public async Task MockPayment_SuccessNotifiesOnce()
    {
        var bill = CreateUnpaidBill();
        var notifications = new RecordingNotificationService();
        var (service, db) = CreatePaymentScenario(bill, notifications: notifications);

        var order = await service.CreateRazorpayOrderAsync(bill.Id, new(Guid.NewGuid()));
        await service.VerifyRazorpayPaymentAsync(new(order.OrderId, "pay_test", "test_signature"));

        var notification = Assert.Single(notifications.Requests);
        Assert.Equal(NotificationEvent.PaymentSucceeded, notification.Event);
        Assert.Equal("Payment", notification.ReferenceType);
        Assert.Equal(Assert.Single(db.PaymentTransactions).Id, notification.ReferenceId);
    }

    [Fact]
    public async Task MockPayment_FailureDoesNotNotify()
    {
        var bill = CreateUnpaidBill();
        var notifications = new RecordingNotificationService();
        var (service, _) = CreatePaymentScenario(bill, paymentStatus: "failed", notifications: notifications);

        var order = await service.CreateRazorpayOrderAsync(bill.Id, new(Guid.NewGuid()));
        await service.RecordRazorpayFailureAsync(new(order.OrderId, "pay_test"));

        Assert.Empty(notifications.Requests);
    }

    private static (BillService Service, BillingDatabase Db, GenerateBillRequest Request) CreateBillingScenario(
        int units, INotificationService? notifications = null)
    {
        var owner = new User { Name = "Customer" };
        var zone = new Zone { Name = "Zone" };
        var meter = new Meter { MeterNumber = "M-01", OwnerId = owner.Id, Owner = owner, ZoneId = zone.Id, Zone = zone };
        var opening = new MeterReading
        {
            MeterId = meter.Id, ReadingValue = 1000m, ReadingTimestampUtc = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero)
        };
        var closing = new MeterReading
        {
            MeterId = meter.Id, ReadingValue = 1000m + units, ReadingTimestampUtc = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero)
        };
        var db = new BillingDatabase(meter, opening, closing);
        return (new BillService(db, new QueryExecutor(), new CurrentUser(Guid.NewGuid(), UserRole.EnterpriseAdmin), CreateTariff(), notifications),
            db, new GenerateBillRequest(meter.Id, "2026-12"));
    }

    private static BillingTariffOptions CreateTariff() => new()
        {
            DueDayOfFollowingMonth = 12,
            LateFee = 25m,
            Progressive = new ProgressiveTariffOptions
            {
                FirstSlabLimit = 100m,
                SecondSlabLimit = 200m,
                FirstSlabRate = 3.50m,
                SecondSlabRate = 4.80m,
                ThirdSlabRate = 6.00m,
                FixedCharge = 50m,
                TaxRate = 0.05m
            }
        };

    private static Bill CreateUnpaidBill() => new()
    {
        UserId = Guid.NewGuid(),
        Status = BillStatus.Unpaid,
        DueDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7),
        Amount = 420m
    };

    private static (PaymentService Service, BillingDatabase Db) CreatePaymentScenario(
        Bill bill, string paymentStatus = "captured", INotificationService? notifications = null)
    {
        var db = new BillingDatabase(bill);
        return (new PaymentService(db, new QueryExecutor(), new CurrentUser(bill.UserId, UserRole.EndUser),
            new FakeRazorpayGateway(paymentStatus), CreateTariff(), notifications), db);
    }

    private sealed class RecordingNotificationService : INotificationService
    {
        public List<NotificationRequest> Requests { get; } = [];

        public Task NotifyAsync(NotificationRequest request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRazorpayGateway(string paymentStatus) : IRazorpayGateway
    {
        private const string OrderId = "order_test";
        private long _amountPaise;
        public string KeyId => "rzp_test_example";
        public string Currency => "INR";
        public bool IsConfigured => true;

        public bool VerifyPaymentSignature(string orderId, string paymentId, string signature) =>
            (orderId, paymentId, signature) == (OrderId, "pay_test", "test_signature");

        public Task<RazorpayOrderResponse> CreateOrderAsync(
            RazorpayOrderRequest request, CancellationToken cancellationToken = default)
        {
            _amountPaise = request.AmountPaise;
            return Task.FromResult(new RazorpayOrderResponse(OrderId, _amountPaise, Currency));
        }

        public Task<RazorpayPaymentDetails> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new RazorpayPaymentDetails(paymentId, OrderId, _amountPaise, Currency, paymentStatus,
                "upi", DateTimeOffset.UtcNow.ToUnixTimeSeconds(), paymentStatus == "failed" ? "Test payment declined." : null));

        public Task<RazorpayPaymentDetails> CapturePaymentAsync(
            string paymentId, long amountPaise, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed record CurrentUser(Guid? UserId, UserRole? Role) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public string UserName => "Test account";
        public Guid? ZoneId => null;
    }

    private sealed class BillingDatabase(params object[] seed) : IApplicationDbContext
    {
        private readonly List<object> _stored = [..seed];
        private readonly List<object> _pending = [];
        private readonly Dictionary<string, int> _allocatedCodes = [];

        public IQueryable<User> Users => Query<User>();
        public IQueryable<Zone> Zones => Query<Zone>();
        public IQueryable<Meter> Meters => Query<Meter>();
        public IQueryable<MeterReading> MeterReadings => Query<MeterReading>();
        public IQueryable<Bill> Bills => Query<Bill>();
        public IQueryable<BillDay> BillDays => Query<BillDay>();
        public IQueryable<PaymentTransaction> PaymentTransactions => Query<PaymentTransaction>();
        public IQueryable<Alert> Alerts => Query<Alert>();
        public IQueryable<Notification> Notifications => Query<Notification>();
        public IQueryable<AuditLog> AuditLogs => Query<AuditLog>();
        public IQueryable<ZoneSettings> ZoneSettings => Query<ZoneSettings>();
        public IQueryable<EnterpriseSettings> EnterpriseSettings => Query<EnterpriseSettings>();
        public IQueryable<UserNotificationPreference> UserNotificationPreferences => Query<UserNotificationPreference>();
        public IQueryable<PasswordResetToken> PasswordResetTokens => Query<PasswordResetToken>();
        public IQueryable<MailMessage> MailMessages => Query<MailMessage>();

        private IQueryable<T> Query<T>() => _stored.OfType<T>().AsQueryable();
        public void AddEntity<T>(T entity) where T : class
        {
            if (entity is Bill bill)
            {
                bill.Meter = Meters.Single(meter => meter.Id == bill.MeterId);
                bill.User = bill.Meter.Owner;
            }
            _pending.Add(entity);
        }
        public void UpdateEntity<T>(T entity) where T : class => Assert.Contains(entity, _stored);
        public void RemoveEntity<T>(T entity) where T : class => throw new NotSupportedException();

        public Task<IReadOnlyList<string>> AllocateDisplayCodesAsync(
            string prefix, int minimumDigits, int count, CancellationToken cancellationToken = default)
        {
            var next = _allocatedCodes.GetValueOrDefault(prefix) + 1;
            _allocatedCodes[prefix] = next + count - 1;
            IReadOnlyList<string> codes = Enumerable.Range(next, count)
                .Select(number => prefix + number.ToString($"D{minimumDigits}")).ToArray();
            return Task.FromResult(codes);
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var count = _pending.Count;
            _stored.AddRange(_pending);
            _pending.Clear();
            return Task.FromResult(count);
        }
    }

    private sealed class QueryExecutor : IAsyncQueryableExecutor
    {
        public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Count());
        public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.ToList());
        public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.FirstOrDefault());
        public Task<bool> AnyAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Any());
    }
}
