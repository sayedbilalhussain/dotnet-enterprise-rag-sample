using Rag.Core.Generation;

namespace Rag.Core.Tests;

public sealed class CitationValidatorTests
{
    [Fact]
    public void Answer_citing_existing_sources_is_valid()
    {
        var check = CitationValidator.Validate("Leave carries over [1]. It expires in March [2].", sourceCount: 2);

        Assert.True(check.IsValid);
        Assert.Equal([1, 2], check.Cited);
        Assert.Empty(check.Unknown);
    }

    [Fact]
    public void Grouped_citations_are_parsed()
    {
        var check = CitationValidator.Validate("Both apply [1, 3].", sourceCount: 3);

        Assert.Equal([1, 3], check.Cited);
    }

    [Theory]
    [InlineData("This cites a source that does not exist [3].", 2)]
    [InlineData("Zero is not a source number [0].", 2)]
    [InlineData("Mixed [1] and invented [7].", 2)]
    public void Answer_citing_unknown_sources_is_invalid(string answer, int sourceCount)
    {
        var check = CitationValidator.Validate(answer, sourceCount);

        Assert.False(check.IsValid);
        Assert.NotEmpty(check.Unknown);
    }

    [Fact]
    public void Answer_without_citations_is_invalid()
    {
        Assert.False(CitationValidator.Validate("Employees get 22 days.", sourceCount: 2).IsValid);
    }

    [Fact]
    public void Refusal_is_valid_without_citations()
    {
        var check = CitationValidator.Validate("I don't have that information.", sourceCount: 2);

        Assert.True(check.IsRefusal);
        Assert.True(check.IsValid);
    }

    [Fact]
    public void Years_in_brackets_are_not_citations()
    {
        var check = CitationValidator.Validate("Policy version [2026] applies [1].", sourceCount: 1);

        Assert.Equal([1], check.Cited);
        Assert.Empty(check.Unknown);
    }
}
