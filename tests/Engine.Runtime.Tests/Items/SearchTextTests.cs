using Engine.Runtime.Items;

namespace Engine.Runtime.Tests.Items;

public sealed class SearchTextTests
{
    [Theory]
    [InlineData("Arabic kaf and yeh", "\u0643\u064A", "\u06A9\u06CC")]
    [InlineData("vowel marks", "\u0628\u0650\u0631\u06CC\u0627\u0646\u06CC", "\u0628\u0631\u06CC\u0627\u0646\u06CC")]
    [InlineData("yeh with hamza", "\u0686\u0627\u0626\u06D2", "\u0686\u0627\u06CC\u06D2")]
    [InlineData("two forms of heh", "\u06BE", "\u06C1")]
    [InlineData("stretched word and invisible joiner", "\u0628\u0640\u200C\u0631", "\u0628\u0631")]
    [InlineData("Urdu and Arabic digits", "\u06F1\u06F2 \u0661\u0662", "12 12")]
    [InlineData("capitals, accents and spaces", "  Caf\u00E9   LATTE ", "cafe latte")]
    public void Different_ways_to_type_a_word_become_the_same(string what, string typed, string expected) =>
        Assert.True(expected == SearchText.From(typed), what);

    [Fact]
    public void Different_words_stay_different() => Assert.NotEqual(SearchText.From("\u062F\u0627\u0644"), SearchText.From("\u0686\u0627\u0648\u0644"));
}
