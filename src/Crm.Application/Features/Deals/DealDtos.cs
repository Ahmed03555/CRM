using Crm.Domain.Deals;

namespace Crm.Application.Features.Deals;

public sealed record DealListItemDto(
    Guid Id,
    string Title,
    decimal Amount,
    string Currency,
    Guid StageId,
    string StageName,
    DealStatus Status,
    int Probability,
    Guid? CompanyId,
    string? CompanyName,
    Guid OwnerId,
    string? OwnerName,
    DateOnly? ExpectedCloseDate,
    DateTime CreatedAtUtc);

public sealed record DealLineItemDto(
    Guid Id, Guid ProductId, string ProductName, int Quantity, decimal UnitPrice, decimal DiscountPercent, decimal Total);

public sealed record DealDetailsDto(
    Guid Id,
    string Title,
    decimal Amount,
    string Currency,
    Guid PipelineId,
    Guid StageId,
    string StageName,
    DealStatus Status,
    int Probability,
    Guid? CompanyId,
    string? CompanyName,
    Guid? ContactId,
    string? ContactName,
    Guid OwnerId,
    string? OwnerName,
    DateOnly? ExpectedCloseDate,
    string? LostReason,
    DateTime? ClosedAtUtc,
    List<string> Tags,
    List<DealLineItemDto> LineItems,
    DateTime CreatedAtUtc,
    ulong Version);

/// <summary>Kanban card — deliberately tiny so a board with hundreds of deals stays light.</summary>
public sealed record DealCardDto(Guid Id, string Title, decimal Amount, string Currency, string? CompanyName, Guid OwnerId, DateOnly? ExpectedCloseDate);

public sealed record DealBoardColumnDto(Guid StageId, string StageName, int Order, int Probability, int DealCount, decimal TotalAmount, decimal WeightedAmount, List<DealCardDto> Deals);

public sealed record DealBoardDto(Guid PipelineId, string PipelineName, List<DealBoardColumnDto> Columns);
