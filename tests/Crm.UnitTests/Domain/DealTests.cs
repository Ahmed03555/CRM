using Crm.Domain.Deals;
using Crm.Domain.Pipelines;

namespace Crm.UnitTests.Domain;

public sealed class DealTests
{
    private static readonly DateTime Now = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    private static (Pipeline Pipeline, PipelineStage Open, PipelineStage Won, PipelineStage Lost) CreatePipeline()
    {
        var pipeline = Pipeline.Create("Sales", isDefault: true);
        var open = pipeline.AddStage("Proposal", 40, StageType.Open);
        var won = pipeline.AddStage("Won", 100, StageType.Won);
        var lost = pipeline.AddStage("Lost", 0, StageType.Lost);
        return (pipeline, open, won, lost);
    }

    private static Deal CreateDeal(PipelineStage stage) =>
        Deal.Create("Big deal", 1000m, "usd", stage, null, null, Guid.NewGuid(), null, ["VIP", "vip", " q1 "]);

    [Fact]
    public void Create_takes_probability_from_stage_and_normalises_input()
    {
        var (_, open, _, _) = CreatePipeline();

        var deal = CreateDeal(open);

        deal.Status.ShouldBe(DealStatus.Open);
        deal.Probability.ShouldBe(40);
        deal.Currency.ShouldBe("USD");
        deal.Tags.ShouldBe(["vip", "q1"]);
    }

    [Fact]
    public void Moving_to_won_stage_closes_the_deal_and_raises_events()
    {
        var (_, open, won, _) = CreatePipeline();
        var deal = CreateDeal(open);

        var result = deal.MoveToStage(won, Now);

        result.IsSuccess.ShouldBeTrue();
        deal.Status.ShouldBe(DealStatus.Won);
        deal.ClosedAtUtc.ShouldBe(Now);
        deal.DomainEvents.ShouldContain(e => e is DealWonEvent);
        deal.DomainEvents.ShouldContain(e => e is DealStageChangedEvent);
    }

    [Fact]
    public void MarkLost_records_reason()
    {
        var (_, open, _, lost) = CreatePipeline();
        var deal = CreateDeal(open);

        deal.MarkLost(lost, "Budget cut", Now).IsSuccess.ShouldBeTrue();

        deal.Status.ShouldBe(DealStatus.Lost);
        deal.LostReason.ShouldBe("Budget cut");
        deal.Probability.ShouldBe(0);
    }

    [Fact]
    public void Stage_from_another_pipeline_is_rejected()
    {
        var (_, open, _, _) = CreatePipeline();
        var (_, otherStage, _, _) = CreatePipeline();
        var deal = CreateDeal(open);

        var result = deal.MoveToStage(otherStage, Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(DealErrors.StageFromOtherPipeline);
    }

    [Fact]
    public void Line_items_drive_the_amount()
    {
        var (_, open, _, _) = CreatePipeline();
        var deal = CreateDeal(open);

        deal.AddLineItem(Guid.NewGuid(), "Seat", 10, 25m, 0).IsSuccess.ShouldBeTrue();
        deal.AddLineItem(Guid.NewGuid(), "Onboarding", 1, 1000m, 10).IsSuccess.ShouldBeTrue();

        deal.Amount.ShouldBe(250m + 900m);

        deal.RemoveLineItem(deal.LineItems.First().Id).IsSuccess.ShouldBeTrue();
        deal.Amount.ShouldBe(900m);
    }

    [Fact]
    public void Closed_deal_line_items_are_read_only()
    {
        var (_, open, won, _) = CreatePipeline();
        var deal = CreateDeal(open);
        deal.MarkWon(won, Now);

        deal.AddLineItem(Guid.NewGuid(), "Seat", 1, 25m, 0).Error.ShouldBe(DealErrors.ClosedDealIsReadOnly);
    }
}
