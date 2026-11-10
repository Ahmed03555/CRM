using System.Data.SqlTypes;
using Crm.Domain.Common;

namespace Crm.UnitTests.Domain;

public sealed class SequentialGuidTests
{
    /// <summary>SqlGuid.CompareTo implements SQL Server's byte ordering for uniqueidentifier.</summary>
    [Fact]
    public void Ids_sort_in_creation_order_the_way_SQL_Server_sorts_them()
    {
        var start = DateTimeOffset.UtcNow;
        var ids = Enumerable.Range(0, 5_000)
            .Select(i => SequentialGuid.Create(start.AddMilliseconds(i / 10))) // 10 ids per millisecond
            .ToList();

        var sqlServerOrder = ids.OrderBy(id => new SqlGuid(id)).ToList();

        sqlServerOrder.ShouldBe(ids);
    }

    [Fact]
    public void Ids_are_unique_and_unpredictable()
    {
        var ids = Enumerable.Range(0, 10_000).Select(_ => SequentialGuid.Create()).ToList();
        ids.Distinct().Count().ShouldBe(ids.Count);
        // 8 random bytes per id: two ids from the same millisecond still differ in their random part.
        ids[0].ToByteArray()[..8].ShouldNotBe(ids[1].ToByteArray()[..8]);
    }
}
