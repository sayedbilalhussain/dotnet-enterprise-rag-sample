namespace Rag.Core.Tests;

public sealed class AnswerCacheKeyTests
{
    [Fact]
    public void Different_permission_scopes_never_share_a_key()
    {
        var engineering = AnswerCacheKey.Create("What is the rollback rule?", ["all-employees", "engineering"], 5);
        var everyone = AnswerCacheKey.Create("What is the rollback rule?", ["all-employees"], 5);

        Assert.NotEqual(engineering, everyone);
    }

    [Fact]
    public void Group_order_and_question_whitespace_or_case_do_not_matter()
    {
        var a = AnswerCacheKey.Create("What is the  rollback rule?", ["engineering", "all-employees"], 5);
        var b = AnswerCacheKey.Create(" what is the rollback RULE? ", ["all-employees", "engineering"], 5);

        Assert.Equal(a, b);
    }

    [Fact]
    public void Top_k_is_part_of_the_key()
    {
        Assert.NotEqual(AnswerCacheKey.Create("q", ["g"], 3), AnswerCacheKey.Create("q", ["g"], 5));
    }
}
