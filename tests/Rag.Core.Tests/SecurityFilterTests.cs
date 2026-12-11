using Rag.Providers.Azure;

namespace Rag.Core.Tests;

public sealed class SecurityFilterTests
{
    [Fact]
    public void Builds_search_in_filter_for_groups()
    {
        var filter = SecurityFilter.ForGroups(["all-employees", "engineering", "engineering"]);

        Assert.Equal("group_ids/any(g: search.in(g, 'all-employees,engineering', ','))", filter);
    }

    [Theory]
    [InlineData("finance,hr")]
    [InlineData("x') or true or ('")]
    [InlineData(" ")]
    public void Rejects_group_ids_that_could_widen_the_filter(string group)
    {
        Assert.Throws<ArgumentException>(() => SecurityFilter.ForGroups([group]));
    }

    [Fact]
    public void Rejects_empty_group_list()
    {
        Assert.Throws<ArgumentException>(() => SecurityFilter.ForGroups([]));
    }
}
