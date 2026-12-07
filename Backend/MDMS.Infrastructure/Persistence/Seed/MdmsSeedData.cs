using System.Security.Cryptography;
using System.Text;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Persistence.Seed;

internal static class MdmsSeedData
{
    private const string DemoPassword = "MdmsDemo123!";
    // Keep seeded activity aligned with the current date so rolling dashboards stay populated.
    private static readonly DateTimeOffset AnchorUtc = DateTimeOffset.UtcNow;
    private static readonly DateOnly AnchorMonthStart = DateOnly.FromDateTime(AnchorUtc.UtcDateTime);

    private static readonly (string Code, string Name, string Location, string Pincode, string Description, double Lat, double Lng)[] ZoneSpecs =
    [
        ("Z01", "Koramangala", "Bengaluru South", "560034", "High-density residential and commercial distribution feeder", 12.9352, 77.6245),
        ("Z02", "Indiranagar", "Bengaluru East", "560038", "Mixed commercial corridors and residential blocks", 12.9784, 77.6408),
        ("Z03", "Whitefield", "Bengaluru IT Corridor", "560066", "Tech parks, industrial feeders, and apartment complexes", 12.9698, 77.7500),
        ("Z04", "Jayanagar", "Bengaluru Central-South", "560011", "Established residential blocks and local retail substations", 12.9308, 77.5838),
        ("Z05", "Electronic City", "Bengaluru South-East", "560100", "Industrial campuses and high-load residential feeders", 12.8452, 77.6602)
    ];

    private static readonly string[] FirstNames =
    [
        "Aarav", "Diya", "Rohan", "Ananya", "Vikram", "Priya",
        "Karthik", "Sneha", "Siddharth", "Meera", "Arjun", "Kavya",
        "Nikhil", "Ishita", "Pranav", "Nandini", "Rahul", "Pooja"
    ];

    private static readonly string[] LastNames =
    [
        "Sharma", "Patel", "Nair", "Reddy", "Iyer", "Kulkarni",
        "Menon", "Rao", "Verma", "Joshi", "Deshmukh", "Bhat"
    ];

    public static async Task SeedAsync(
        ApplicationDbContext context,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        await SeedEnterpriseSettingsAsync(context, logger, cancellationToken);

        var (zones, customers) = await EnsureZonesAndUsersAsync(context, logger, cancellationToken);
        await EnsurePasswordHashesAsync(context, logger, cancellationToken);
        var meters = await EnsureMetersAsync(context, zones, customers, logger, cancellationToken);
        await EnsureMeterReadingsAsync(context, meters, zones, logger, cancellationToken);
        await EnsureBillsAsync(context, customers, meters, logger, cancellationToken);
        await EnsureAlertsAsync(context, zones, meters, logger, cancellationToken);
        await EnsureNotificationsAsync(context, customers, logger, cancellationToken);
        await EnsureAuditLogsAsync(context, zones, customers, logger, cancellationToken);
        await EnsureMailMessagesAsync(context, customers, logger, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task SeedEnterpriseSettingsAsync(
        ApplicationDbContext context,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await context.EnterpriseSettings.AnyAsync(cancellationToken))
        {
            return;
        }

        var settings = new EnterpriseSettings(DeterministicGuid("enterprise-settings"))
        {
            DataRetentionDays = 365,
            AutoLogoutMinutes = 30,
            AuditLogRetentionDays = 730,
            Timezone = "Asia/Kolkata",
            DefaultLanguage = "en-IN",
            Currency = "INR",
            DefaultEmailNotifications = true,
            DefaultSmsNotifications = false
        };

        await context.EnterpriseSettings.AddAsync(settings, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded EnterpriseSettings.");
    }

    private static async Task<(List<Zone> Zones, List<User> Customers)> EnsureZonesAndUsersAsync(
        ApplicationDbContext context,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await context.Zones.AnyAsync(cancellationToken))
        {
            var existingZones = await context.Zones
                .OrderBy(z => z.Code)
                .ToListAsync(cancellationToken);
            var existingCustomers = await context.Users
                .Where(u => u.Role == UserRole.EndUser)
                .OrderBy(u => u.Code)
                .ToListAsync(cancellationToken);
            return (existingZones, existingCustomers);
        }

        // Phase 1 insert: create Zones first without AdminId to avoid circular FK insert order.
        var zones = new List<Zone>(ZoneSpecs.Length);
        for (var i = 0; i < ZoneSpecs.Length; i++)
        {
            var spec = ZoneSpecs[i];
            zones.Add(new Zone(DeterministicGuid($"zone:{spec.Code}"))
            {
                Code = spec.Code,
                Name = spec.Name,
                Location = spec.Location,
                Pincode = spec.Pincode,
                Description = spec.Description,
                Latitude = spec.Lat,
                Longitude = spec.Lng,
                Status = i == 4 ? ZoneStatus.Active : ZoneStatus.Active
            });
        }

        await context.Zones.AddRangeAsync(zones, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        var users = new List<User>();
        var preferences = new List<UserNotificationPreference>();
        var zoneSettings = new List<ZoneSettings>();
        var zoneAdmins = new Dictionary<Guid, User>();
        var customers = new List<User>();

        // 2 Enterprise Admins
        var enterpriseAdmins = new[]
        {
            ("E01", "Rajeshwari Iyer", "enterprise.admin@mdms.in", "+91-98450-10001", new DateTimeOffset(2024, 3, 15, 9, 0, 0, TimeSpan.Zero)),
            ("E02", "Suresh Kulkarni", "ops.director@mdms.in", "+91-98450-10002", new DateTimeOffset(2025, 1, 10, 9, 0, 0, TimeSpan.Zero))
        };

        foreach (var (code, name, email, phone, createdAt) in enterpriseAdmins)
        {
            var user = new User(DeterministicGuid($"user:{code}"), createdAt)
            {
                Code = code,
                Name = name,
                Email = email,
                PasswordHash = HashDemoPassword(),
                Phone = phone,
                Role = UserRole.EnterpriseAdmin,
                Status = UserStatus.Active,
                ZoneId = null
            };
            users.Add(user);
            preferences.Add(new UserNotificationPreference(DeterministicGuid($"pref:{code}"))
            {
                UserId = user.Id,
                EmailEnabled = true,
                SmsEnabled = code == "E01"
            });
        }

        // 1 Zone Admin + 12 Customers per zone (5 Zone Admins, 60 Customers)
        var customerCounter = 1;
        for (var zi = 0; zi < zones.Count; zi++)
        {
            var zone = zones[zi];
            var adminCode = $"ZA{zi + 1:D2}";
            var adminName = $"{FirstNames[(zi * 3) % FirstNames.Length]} {LastNames[(zi * 2) % LastNames.Length]}";
            var adminUser = new User(
                DeterministicGuid($"user:{adminCode}"),
                new DateTimeOffset(2024, 4 + zi, 1, 8, 30, 0, TimeSpan.Zero))
            {
                Code = adminCode,
                Name = adminName,
                Email = $"zone.{zone.Code.ToLowerInvariant()}@mdms.in",
                PasswordHash = HashDemoPassword(),
                Phone = $"+91-98451-{20000 + zi:D5}",
                Role = UserRole.ZoneAdmin,
                Status = UserStatus.Active,
                ZoneId = zone.Id
            };
            users.Add(adminUser);
            zoneAdmins[zone.Id] = adminUser;

            preferences.Add(new UserNotificationPreference(DeterministicGuid($"pref:{adminCode}"))
            {
                UserId = adminUser.Id,
                EmailEnabled = true,
                SmsEnabled = true
            });

            zoneSettings.Add(new ZoneSettings(DeterministicGuid($"zone-settings:{zone.Code}"))
            {
                ZoneId = zone.Id,
                HighConsumptionThreshold = 650m + (zi * 50m),
                LowConsumptionThreshold = 15m,
                LowVoltageThreshold = 205m,
                HighVoltageThreshold = 250m,
                TamperAlertsEnabled = true,
                AbnormalFrequencyMinutes = 15,
                InactiveMeterHours = 24,
                EmailNotifications = true,
                SmsNotifications = zi % 2 == 0
            });

            for (var ci = 0; ci < 12; ci++)
            {
                var customerCode = $"U{customerCounter:D3}";
                var fullName = $"{FirstNames[(customerCounter + zi) % FirstNames.Length]} {LastNames[(customerCounter * 2 + ci) % LastNames.Length]}";
                var createdYear = 2024 + (ci % 3);
                var createdMonth = ((ci + zi) % 11) + 1;
                var createdAt = new DateTimeOffset(createdYear, createdMonth, ((ci * 2) % 27) + 1, 10, 0, 0, TimeSpan.Zero);
                var isDeactivated = ci == 11 && zi % 2 == 1;

                var customer = new User(DeterministicGuid($"user:{customerCode}"), createdAt)
                {
                    Code = customerCode,
                    Name = fullName,
                    Email = $"{customerCode.ToLowerInvariant()}@customers.mdms.in",
                    PasswordHash = HashDemoPassword(),
                    Phone = $"+91-9900{zi:D1}-{10000 + customerCounter:D5}",
                    Role = UserRole.EndUser,
                    Status = isDeactivated ? UserStatus.Deactivated : UserStatus.Active,
                    DeactivatedAtUtc = isDeactivated ? AnchorUtc.AddDays(-20) : null,
                    ZoneId = zone.Id
                };

                users.Add(customer);
                customers.Add(customer);
                preferences.Add(new UserNotificationPreference(DeterministicGuid($"pref:{customerCode}"))
                {
                    UserId = customer.Id,
                    EmailEnabled = customerCounter % 5 != 0,
                    SmsEnabled = customerCounter % 2 == 1
                });

                customerCounter++;
            }
        }

        await context.Users.AddRangeAsync(users, cancellationToken);
        await context.UserNotificationPreferences.AddRangeAsync(preferences, cancellationToken);
        await context.ZoneSettings.AddRangeAsync(zoneSettings, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        foreach (var zone in zones)
        {
            zone.AdminId = zoneAdmins[zone.Id].Id;
        }
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Seeded {ZoneCount} zones, {UserCount} users ({CustomerCount} customers), ZoneSettings, and UserNotificationPreferences.",
            zones.Count,
            users.Count,
            customers.Count);

        return (zones, customers);
    }

    private static async Task<List<Meter>> EnsureMetersAsync(
        ApplicationDbContext context,
        List<Zone> zones,
        List<User> customers,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await context.Meters.AnyAsync(cancellationToken))
        {
            return await context.Meters
                .OrderBy(m => m.Code)
                .ToListAsync(cancellationToken);
        }

        var zoneById = zones.ToDictionary(z => z.Id);
        var meters = new List<Meter>();
        var meterSeq = 1;

        var customersByZone = customers
            .Where(c => c.ZoneId.HasValue)
            .GroupBy(c => c.ZoneId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(c => c.Code).ToList());

        foreach (var zone in zones)
        {
            var zoneCustomers = customersByZone[zone.Id];
            for (var idx = 0; idx < zoneCustomers.Count; idx++)
            {
                var owner = zoneCustomers[idx];
                meters.Add(CreateMeter(
                    meterSeq++,
                    owner,
                    zone,
                    idx == 10 ? MeterStatus.Maintenance :
                    owner.Status == UserStatus.Deactivated ? MeterStatus.Deactivated : MeterStatus.Active,
                    idx % 5 == 4 ? TariffCategory.Commercial : TariffCategory.Residential,
                    $"Block {(idx % 4) + 1}, {zone.Name}, {zone.Location}"));

                // First 3 customers per zone own a second meter (multi-meter ownership rule)
                if (idx < 3)
                {
                    meters.Add(CreateMeter(
                        meterSeq++,
                        owner,
                        zone,
                        idx == 2 && zone.Code == "Z03" ? MeterStatus.Maintenance : MeterStatus.Active,
                        idx == 0 ? TariffCategory.Commercial : TariffCategory.Industrial,
                        $"Commercial Annex {idx + 1}, {zone.Name}, {zone.Pincode}"));
                }
            }
        }

        await context.Meters.AddRangeAsync(meters, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Seeded {MeterCount} meters across {ZoneCount} zones.", meters.Count, zoneById.Count);
        return meters;
    }

    private static Meter CreateMeter(
        int sequence,
        User owner,
        Zone zone,
        MeterStatus status,
        TariffCategory tariff,
        string address)
    {
        var code = $"M{sequence:D3}";
        var meterNumber = $"KA-{zone.Code}-{1000 + sequence:D4}";
        var baseReading = 1200m + (sequence * 47.25m);

        return new Meter(DeterministicGuid($"meter:{code}"))
        {
            Code = code,
            MeterNumber = meterNumber,
            OwnerId = owner.Id,
            ZoneId = zone.Id,
            Address = address,
            Status = status,
            LastReading = baseReading,
            LastReadingAtUtc = status == MeterStatus.Deactivated ? AnchorUtc.AddDays(-18) : AnchorUtc.AddHours(-1),
            InstalledDate = new DateOnly(2024, (sequence % 11) + 1, (sequence % 27) + 1),
            TariffCategory = tariff
        };
    }

    private static async Task EnsureMeterReadingsAsync(
        ApplicationDbContext context,
        List<Meter> meters,
        List<Zone> zones,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        // Only create/update readings for meters created by this demo seeder.
        // Other meters and their readings are left untouched.
        var seededMeters = meters
            .Where(meter => meter.Id == DeterministicGuid($"meter:{meter.Code}"))
            .ToList();
        if (seededMeters.Count == 0) return;

        // Select 2 meters per zone (10 meters total) for full 365-day + 24-hour reading history
        var fullHistoryMeterIds = seededMeters
            .GroupBy(m => m.ZoneId)
            .SelectMany(g => g.OrderBy(m => m.Code).Take(2))
            .Select(m => m.Id)
            .ToHashSet();

        var zoneIndexById = zones
            .OrderBy(zone => zone.Code)
            .Select((zone, index) => (ZoneId: zone.Id, Index: index))
            .ToDictionary(item => item.ZoneId, item => item.Index);
        var seededMeterIds = seededMeters.Select(meter => meter.Id).ToArray();
        var existingReadingsById = await context.MeterReadings
            .Where(reading => seededMeterIds.Contains(reading.MeterId))
            .ToDictionaryAsync(reading => reading.Id, cancellationToken);
        var newReadings = new List<MeterReading>();
        var anchorDay = DateOnly.FromDateTime(AnchorUtc.UtcDateTime);

        for (var mi = 0; mi < seededMeters.Count; mi++)
        {
            var meter = seededMeters[mi];
            var isFullHistory = fullHistoryMeterIds.Contains(meter.Id);
            var dayCount = isFullHistory ? 365 : 30;
            var runningValue = Math.Max(100m, meter.LastReading - (dayCount * 12m));

            for (var d = dayCount; d >= 1; d--)
            {
                var date = anchorDay.AddDays(-d);
                var dailyConsumption = Math.Round(
                    8.5m + (zoneIndexById[meter.ZoneId] * 1.5m) + ((mi * 3 + d) % 9) * 1.15m, 3);
                runningValue += dailyConsumption;

                UpsertSeededReading(new MeterReading(DeterministicGuid($"reading:{meter.Code}:d:{d}"))
                {
                    MeterId = meter.Id,
                    ReadingValue = runningValue,
                    Consumption = dailyConsumption,
                    ReadingTimestampUtc = new DateTimeOffset(date.Year, date.Month, date.Day, 23, 0, 0, TimeSpan.Zero),
                    Source = "SmartMeter",
                    Notes = d == 1 && meter.Status == MeterStatus.Maintenance ? "Scheduled calibration check" : null
                });
            }

            // Hourly readings for the most recent complete day on the 10 full-history meters
            if (isFullHistory)
            {
                var hourlyBase = runningValue - 14m;
                var hourlyDate = anchorDay.AddDays(-1);
                for (var hour = 0; hour < 24; hour++)
                {
                    var loadFactor = hour is >= 18 and <= 22 ? 0.95m : hour is >= 6 and <= 9 ? 0.72m : 0.38m;
                    var hourlyConsumption = Math.Round(loadFactor + ((mi + hour) % 4) * 0.08m, 3);
                    hourlyBase += hourlyConsumption;

                    UpsertSeededReading(new MeterReading(DeterministicGuid($"reading:{meter.Code}:h:{hour:D2}"))
                    {
                        MeterId = meter.Id,
                        ReadingValue = hourlyBase,
                        Consumption = hourlyConsumption,
                        ReadingTimestampUtc = new DateTimeOffset(hourlyDate.Year, hourlyDate.Month, hourlyDate.Day, hour, 0, 0, TimeSpan.Zero),
                        Source = "SmartMeter",
                        Notes = "Hourly interval snapshot"
                    });
                }
            }
        }

        await context.MeterReadings.AddRangeAsync(newReadings, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Seeded or refreshed {ReadingCount} demo MeterReadings (including 365-day & 24-hour series).",
            seededMeters.Sum(meter => fullHistoryMeterIds.Contains(meter.Id) ? 365 + 24 : 30));

        void UpsertSeededReading(MeterReading seededReading)
        {
            if (existingReadingsById.TryGetValue(seededReading.Id, out var existingReading))
            {
                existingReading.ReadingValue = seededReading.ReadingValue;
                existingReading.Consumption = seededReading.Consumption;
                existingReading.ReadingTimestampUtc = seededReading.ReadingTimestampUtc;
                existingReading.Source = seededReading.Source;
                existingReading.Notes = seededReading.Notes;
                return;
            }

            newReadings.Add(seededReading);
        }
    }

    private static async Task EnsureBillsAsync(
        ApplicationDbContext context,
        List<User> customers,
        List<Meter> meters,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await context.Bills.AnyAsync(cancellationToken))
        {
            return;
        }

        var primaryMeterByOwner = meters
            .GroupBy(m => m.OwnerId)
            .ToDictionary(g => g.Key, g => g.OrderBy(m => m.Code).First());

        // First customer in each zone gets BillDays for all 12 months; remaining customers get BillDays on latest 2 months.
        var fullBillDayOwnerIds = customers
            .Where(c => c.ZoneId.HasValue)
            .GroupBy(c => c.ZoneId!.Value)
            .Select(g => g.OrderBy(c => c.Code).First().Id)
            .ToHashSet();

        var bills = new List<Bill>();
        var billDays = new List<BillDay>();
        var billSeq = 1;

        for (var ci = 0; ci < customers.Count; ci++)
        {
            var customer = customers[ci];
            if (!primaryMeterByOwner.TryGetValue(customer.Id, out var meter))
            {
                continue;
            }

            var includeAllMonthsDays = fullBillDayOwnerIds.Contains(customer.Id);

            // 12 months per customer (monthsOffset 12 down to 1 before AnchorMonthStart)
            for (var mOffset = 12; mOffset >= 1; mOffset--)
            {
                var monthStart = AnchorMonthStart.AddMonths(-mOffset);
                var daysInMonth = DateTime.DaysInMonth(monthStart.Year, monthStart.Month);
                var billingMonth = $"{monthStart.Year:D4}-{monthStart.Month:D2}";
                var generatedDate = monthStart.AddMonths(1);
                var dueDate = generatedDate.AddDays(14);

                // Guarantee every customer has Paid (10 months), Overdue (1 month), and Pending (latest month)
                var status = mOffset switch
                {
                    1 => BillStatus.Pending,
                    2 => BillStatus.Overdue,
                    _ => BillStatus.Paid
                };

                DateOnly? paidDate = status == BillStatus.Paid ? generatedDate.AddDays(5 + (ci % 6)) : null;

                var tariffRate = meter.TariffCategory switch
                {
                    TariffCategory.Industrial => 9.25m,
                    TariffCategory.Commercial => 7.80m,
                    _ => 5.60m
                };

                var billCode = $"B{billSeq:D4}";
                billSeq++;

                var billId = DeterministicGuid($"bill:{billCode}");
                decimal totalUnits = 0m;
                decimal totalAmount = 0m;
                var createDays = includeAllMonthsDays || mOffset <= 2;

                var meterBase = 1000m + ((13 - mOffset) * 280m) + (ci * 15m);

                for (var day = 1; day <= daysInMonth; day++)
                {
                    var dailyUnits = Math.Round(8.2m + ((ci + mOffset + day) % 7) * 1.1m, 3);
                    var dailyCost = Math.Round(dailyUnits * tariffRate, 2);
                    totalUnits += dailyUnits;
                    totalAmount += dailyCost;

                    if (createDays)
                    {
                        meterBase += dailyUnits;
                        billDays.Add(new BillDay(DeterministicGuid($"billday:{billCode}:{day:D2}"))
                        {
                            BillId = billId,
                            Date = new DateOnly(monthStart.Year, monthStart.Month, day),
                            Reading = Math.Round(meterBase, 3),
                            Consumption = dailyUnits,
                            Cost = dailyCost
                        });
                    }
                }

                bills.Add(new Bill(billId)
                {
                    Code = billCode,
                    UserId = customer.Id,
                    MeterId = meter.Id,
                    BillingMonth = billingMonth,
                    Units = Math.Round(totalUnits, 3),
                    Amount = Math.Round(totalAmount, 2),
                    GeneratedDate = generatedDate,
                    DueDate = dueDate,
                    PaidDate = paidDate,
                    Status = status
                });
            }
        }

        await context.Bills.AddRangeAsync(bills, cancellationToken);
        await context.BillDays.AddRangeAsync(billDays, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Seeded {BillCount} bills and {BillDayCount} daily breakdown rows.", bills.Count, billDays.Count);
    }

    private static async Task EnsureAlertsAsync(
        ApplicationDbContext context,
        List<Zone> zones,
        List<Meter> meters,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await context.Alerts.AnyAsync(cancellationToken))
        {
            return;
        }

        var metersByZone = meters
            .GroupBy(m => m.ZoneId)
            .ToDictionary(g => g.Key, g => g.OrderBy(m => m.Code).ToList());

        var alertTemplates = new (string Title, string Message, AlertSeverity Severity)[]
        {
            ("Meter Tamper Seal Triggered", "Enclosure tamper contact opened outside maintenance window.", AlertSeverity.Critical),
            ("Sustained High Load Consumption", "Interval usage exceeded configured zone high-consumption threshold.", AlertSeverity.Warning),
            ("Under-Voltage Feeder Dip", "Phase voltage dropped below safe operating threshold for over 10 minutes.", AlertSeverity.Critical),
            ("Abnormal Reading Interval", "Meter reporting cadence exceeded configured polling interval.", AlertSeverity.Warning),
            ("Inactive Meter Communication", "No telemetry packet received within configured inactivity window.", AlertSeverity.Info)
        };

        var alerts = new List<Alert>(25);
        for (var i = 0; i < 25; i++)
        {
            var zone = zones[i % zones.Count];
            var zoneMeters = metersByZone[zone.Id];
            var meter = zoneMeters[i % zoneMeters.Count];
            var template = alertTemplates[i % alertTemplates.Length];
            var code = $"A{i + 1:D3}";
            var createdAt = AnchorUtc.AddHours(-(i * 9 + 2));
            var status = (i % 3) switch
            {
                0 => AlertStatus.Pending,
                1 => AlertStatus.Acknowledged,
                _ => AlertStatus.Resolved
            };

            alerts.Add(new Alert(DeterministicGuid($"alert:{code}"), createdAt)
            {
                Code = code,
                ZoneId = zone.Id,
                MeterId = meter.Id,
                Title = template.Title,
                Message = $"{template.Message} (Meter {meter.MeterNumber}, {zone.Name})",
                Severity = template.Severity,
                Status = status,
                AcknowledgedAtUtc = status != AlertStatus.Pending ? createdAt.AddMinutes(35) : null,
                ResolvedAtUtc = status == AlertStatus.Resolved ? createdAt.AddHours(4) : null
            });
        }

        await context.Alerts.AddRangeAsync(alerts, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {AlertCount} alerts.", alerts.Count);
    }

    private static async Task EnsureNotificationsAsync(
        ApplicationDbContext context,
        List<User> customers,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await context.Notifications.AnyAsync(cancellationToken))
        {
            return;
        }

        var templates = new (NotificationType Type, string Title, string Message)[]
        {
            (NotificationType.BillGenerated, "Monthly Bill Generated", "Your electricity bill for 2026-11 is now available to review."),
            (NotificationType.PaymentDue, "Payment Due Reminder", "Your recent monthly bill payment is due within 5 days."),
            (NotificationType.PaymentReceived, "Payment Confirmed", "Thank you. Your previous bill payment has been settled."),
            (NotificationType.HighConsumption, "High Usage Notice", "Daily energy consumption crossed 14 kWh yesterday."),
            (NotificationType.Maintenance, "Scheduled Grid Maintenance", "Planned feeder inspection scheduled for Sunday 06:00–08:00 IST.")
        };

        var notifications = new List<Notification>(25);
        for (var i = 0; i < 25; i++)
        {
            // Ensure U001 gets the first 8 notifications and the rest are distributed across customers
            var recipient = i < 8 ? customers[0] : customers[i % customers.Count];
            var template = templates[i % templates.Length];
            var code = $"N{i + 1:D3}";
            var createdAt = AnchorUtc.AddDays(-i).AddHours(-2);
            var isRead = i % 3 == 2;

            notifications.Add(new Notification(DeterministicGuid($"notification:{code}"), createdAt)
            {
                Code = code,
                UserId = recipient.Id,
                Type = template.Type,
                Title = template.Title,
                Message = template.Message,
                IsRead = isRead,
                ReadAtUtc = isRead ? createdAt.AddHours(3) : null
            });
        }

        await context.Notifications.AddRangeAsync(notifications, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {NotificationCount} notifications.", notifications.Count);
    }

    private static async Task EnsureAuditLogsAsync(
        ApplicationDbContext context,
        List<Zone> zones,
        List<User> customers,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await context.AuditLogs.AnyAsync(cancellationToken))
        {
            return;
        }

        var admins = await context.Users
            .Where(u => u.Role == UserRole.EnterpriseAdmin || u.Role == UserRole.ZoneAdmin)
            .OrderBy(u => u.Code)
            .ToListAsync(cancellationToken);

        var actions = new (string Action, string Resource)[]
        {
            ("UpdateZoneSettings", "ZoneSettings"),
            ("CreateMeter", "Meter"),
            ("UpdateMeterStatus", "Meter"),
            ("AcknowledgeAlert", "Alert"),
            ("ResolveAlert", "Alert"),
            ("GenerateZoneReport", "Report"),
            ("UpdateEnterpriseSettings", "EnterpriseSettings"),
            ("AssignZoneAdmin", "Zone")
        };

        var logs = new List<AuditLog>(36);
        for (var i = 0; i < 36; i++)
        {
            var actor = admins[i % admins.Count];
            var action = actions[i % actions.Length];
            var zone = zones[i % zones.Count];
            var customer = customers[i % customers.Count];
            var code = $"LOG{i + 1:D4}";
            var status = i % 11 == 10 ? AuditLogStatus.Failed : AuditLogStatus.Success;

            logs.Add(new AuditLog(DeterministicGuid($"audit:{code}"))
            {
                Code = code,
                TimestampUtc = AnchorUtc.AddHours(-(i * 6)),
                UserId = actor.Id,
                UserName = actor.Name,
                Action = action.Action,
                Resource = action.Resource,
                ResourceId = action.Resource == "Zone" ? zone.Code : customer.Code,
                Status = status,
                Details = status == AuditLogStatus.Failed
                    ? $"Validation rejected for {action.Action} on {zone.Code}"
                    : $"{action.Action} executed for {zone.Name} ({zone.Code})"
            });
        }

        await context.AuditLogs.AddRangeAsync(logs, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {AuditLogCount} audit log entries.", logs.Count);
    }

    private static async Task EnsurePasswordHashesAsync(
        ApplicationDbContext context,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var usersWithoutHash = (await context.Users
            .Where(u => u.PasswordHash == string.Empty)
            .ToListAsync(cancellationToken))
            .Where(user => user.Id == DeterministicGuid($"user:{user.Code}"))
            .ToList();

        if (usersWithoutHash.Count == 0)
        {
            return;
        }

        foreach (var user in usersWithoutHash)
        {
            user.PasswordHash = HashDemoPassword();
        }

        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Backfilled password hashes for {UserCount} existing users.", usersWithoutHash.Count);
    }

    private static async Task EnsureMailMessagesAsync(
        ApplicationDbContext context,
        List<User> customers,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await context.MailMessages.AnyAsync(cancellationToken) || customers.Count == 0)
        {
            return;
        }

        var sampleCustomer = customers[0];
        var welcomeMail = new MailMessage(DeterministicGuid("mail:M001"), AnchorUtc.AddDays(-5))
        {
            ToEmail = sampleCustomer.Email,
            Subject = "Welcome to MDMS - Account setup preview",
            Body = "Sensitive content was redacted from this preview.",
            Type = "account-setup",
            ResetUrl = null,
            SentAtUtc = AnchorUtc.AddDays(-5),
            IsRead = false
        };

        await context.MailMessages.AddAsync(welcomeMail, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded initial mail preview message.");
    }

    private static readonly PasswordHasherService DemoPasswordHasher = new();

    private static string HashDemoPassword() => DemoPasswordHasher.HashPassword(DemoPassword);

    private static Guid DeterministicGuid(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"MDMS.Seed.v1:{key}"));
        Span<byte> guidBytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(guidBytes);
        return new Guid(guidBytes);
    }
}
