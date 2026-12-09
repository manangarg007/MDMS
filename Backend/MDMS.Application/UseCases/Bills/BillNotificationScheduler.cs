using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Bills;

/// <summary>Publishes idempotent due-soon and overdue bill notifications.</summary>
public sealed class BillNotificationScheduler(
    IApplicationDbContext db,
    IAsyncQueryableExecutor executor,
    INotificationService notifications)
{
    private const int DueSoonDays = 3;

    public async Task EvaluateAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var bills = await executor.ToListAsync(db.Bills
            .Where(bill => bill.Status != BillStatus.Paid && bill.DueDate <= today.AddDays(DueSoonDays))
            .Select(bill => new
            {
                bill.Id,
                bill.Code,
                bill.UserId,
                bill.DueDate,
                bill.Amount,
                bill.Status
            }), cancellationToken);

        foreach (var bill in bills)
        {
            var eventType = bill.DueDate < today
                ? NotificationEvent.BillOverdue
                : NotificationEvent.BillDueSoon;
            var title = eventType == NotificationEvent.BillOverdue ? "Bill overdue" : "Bill due soon";
            var body = eventType == NotificationEvent.BillOverdue
                ? $"Bill {bill.Code} for INR {bill.Amount:F2} is overdue."
                : $"Bill {bill.Code} for INR {bill.Amount:F2} is due on {bill.DueDate:dd MMM yyyy}.";

            await notifications.NotifyAsync(new(
                bill.UserId, eventType, "Bill", bill.Id, title, body), cancellationToken);
        }
    }
}
