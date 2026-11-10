using Crm.Domain.Common;
using Crm.Domain.Pipelines;

namespace Crm.Domain.Deals;

public enum DealStatus
{
    Open = 1,
    Won = 2,
    Lost = 3
}

/// <summary>
/// A sales opportunity moving through a pipeline. All state transitions
/// (move stage, win, lose, reopen) go through methods that enforce the rules
/// and raise domain events — handlers never set Status directly.
/// </summary>
public sealed class Deal : AuditableEntity
{
    private readonly List<DealLineItem> _lineItems = [];

    private Deal() { }

    public string Title { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "USD";
    public Guid PipelineId { get; private set; }
    public Guid StageId { get; private set; }
    public PipelineStage? Stage { get; private set; }
    public Guid? CompanyId { get; private set; }
    public Guid? ContactId { get; private set; }
    public Guid OwnerId { get; private set; }
    public DateOnly? ExpectedCloseDate { get; private set; }
    public DealStatus Status { get; private set; }
    public int Probability { get; private set; }
    public string? LostReason { get; private set; }
    public DateTime? ClosedAtUtc { get; private set; }
    public List<string> Tags { get; private set; } = [];
    public IReadOnlyCollection<DealLineItem> LineItems => _lineItems.AsReadOnly();

    public static Deal Create(
        string title, decimal amount, string currency, PipelineStage stage, Guid? companyId,
        Guid? contactId, Guid ownerId, DateOnly? expectedCloseDate, IEnumerable<string>? tags)
    {
        var deal = new Deal
        {
            PipelineId = stage.PipelineId,
            StageId = stage.Id,
            Probability = stage.Probability,
            Status = DealStatus.Open
        };
        deal.Update(title, amount, currency, companyId, contactId, ownerId, expectedCloseDate, tags);
        return deal;
    }

    public void Update(
        string title, decimal amount, string currency, Guid? companyId, Guid? contactId,
        Guid ownerId, DateOnly? expectedCloseDate, IEnumerable<string>? tags)
    {
        Title = title.Trim();
        // With line items the amount is derived from the quote; otherwise it is entered manually.
        Amount = _lineItems.Count > 0 ? Amount : amount;
        Currency = currency.ToUpperInvariant();
        CompanyId = companyId;
        ContactId = contactId;
        OwnerId = ownerId;
        ExpectedCloseDate = expectedCloseDate;
        Tags = Tagging.Normalize(tags);
    }

    public Result MoveToStage(PipelineStage stage, DateTime nowUtc)
    {
        if (stage.PipelineId != PipelineId)
        {
            return DealErrors.StageFromOtherPipeline;
        }

        if (stage.Id == StageId)
        {
            return Result.Success();
        }

        var fromStage = StageId;
        StageId = stage.Id;
        Probability = stage.Probability;

        // Dropping a deal into a Won/Lost column closes it, like in any Kanban CRM.
        switch (stage.Type)
        {
            case StageType.Won:
                Close(DealStatus.Won, null, nowUtc);
                break;
            case StageType.Lost:
                Close(DealStatus.Lost, LostReason ?? "Moved to lost stage", nowUtc);
                break;
            default:
                Status = DealStatus.Open;
                ClosedAtUtc = null;
                LostReason = null;
                break;
        }

        Raise(new DealStageChangedEvent(Id, fromStage, stage.Id));
        return Result.Success();
    }

    public Result MarkWon(PipelineStage wonStage, DateTime nowUtc)
    {
        if (Status == DealStatus.Won) return DealErrors.AlreadyClosed;
        if (wonStage.Type != StageType.Won) return DealErrors.InvalidStageType;
        return MoveToStage(wonStage, nowUtc);
    }

    public Result MarkLost(PipelineStage lostStage, string reason, DateTime nowUtc)
    {
        if (Status == DealStatus.Lost) return DealErrors.AlreadyClosed;
        if (lostStage.Type != StageType.Lost) return DealErrors.InvalidStageType;
        LostReason = reason;
        return MoveToStage(lostStage, nowUtc);
    }

    /// <summary>
    /// Adds a quote line. Once a deal has line items its Amount is DERIVED from them,
    /// so the forecast always matches the quote.
    /// </summary>
    public Result AddLineItem(Guid productId, string productName, int quantity, decimal unitPrice, decimal discountPercent)
    {
        if (Status != DealStatus.Open) return DealErrors.ClosedDealIsReadOnly;
        if (quantity <= 0) return DealErrors.InvalidQuantity;

        _lineItems.Add(DealLineItem.Create(Id, productId, productName, quantity, unitPrice, discountPercent));
        RecalculateAmount();
        return Result.Success();
    }

    public Result RemoveLineItem(Guid lineItemId)
    {
        if (Status != DealStatus.Open) return DealErrors.ClosedDealIsReadOnly;

        var item = _lineItems.FirstOrDefault(i => i.Id == lineItemId);
        if (item is null) return DealErrors.LineItemNotFound;

        _lineItems.Remove(item);
        RecalculateAmount();
        return Result.Success();
    }

    private void RecalculateAmount()
    {
        if (_lineItems.Count > 0)
        {
            Amount = _lineItems.Sum(i => i.Total);
        }
    }

    private void Close(DealStatus status, string? lostReason, DateTime nowUtc)
    {
        Status = status;
        ClosedAtUtc = nowUtc;
        LostReason = lostReason;

        Raise(status == DealStatus.Won
            ? new DealWonEvent(Id, OwnerId, Amount, Currency)
            : new DealLostEvent(Id, OwnerId, lostReason ?? string.Empty));
    }
}

public sealed record DealStageChangedEvent(Guid DealId, Guid FromStageId, Guid ToStageId) : IDomainEvent;
public sealed record DealWonEvent(Guid DealId, Guid OwnerId, decimal Amount, string Currency) : IDomainEvent;
public sealed record DealLostEvent(Guid DealId, Guid OwnerId, string Reason) : IDomainEvent;

public static class DealErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Deals.NotFound", $"Deal '{id}' was not found.");
    public static readonly Error StageFromOtherPipeline = Error.Validation("Deals.StageMismatch", "Stage does not belong to the deal's pipeline.");
    public static readonly Error AlreadyClosed = Error.Conflict("Deals.AlreadyClosed", "Deal is already in that state.");
    public static readonly Error InvalidStageType = Error.Validation("Deals.InvalidStageType", "The pipeline has no stage of the required type.");
    public static readonly Error ClosedDealIsReadOnly = Error.Conflict("Deals.Closed", "Line items of a closed deal cannot be changed.");
    public static readonly Error InvalidQuantity = Error.Validation("Deals.InvalidQuantity", "Quantity must be greater than zero.");
    public static readonly Error LineItemNotFound = Error.NotFound("Deals.LineItemNotFound", "Line item was not found on this deal.");
    public static readonly Error ProductInactive = Error.Validation("Deals.ProductInactive", "Inactive products cannot be added to a deal.");
}
