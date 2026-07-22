using FluentAssertions;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.Tests;

public sealed class AsrContextTermsParserTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \r\n\t,，  ")]
    public void EmptyInputProducesAnExplicitEmptyList(string? raw)
    {
        AsrContextTermsParser.Parse(raw).Should().BeEmpty();
    }

    [Fact]
    public void SeparatesTermsAndDeduplicatesCaseInsensitivelyInFirstSeenOrder()
    {
        var terms = AsrContextTermsParser.Parse("  Elisha, Qwen3-ASR\r\nelisha，U.S.  ");

        terms.Should().Equal("Elisha", "Qwen3-ASR", "U.S.");
    }

    [Theory]
    [InlineData("whole sentence!")]
    [InlineData("生僻词。")]
    [InlineData("term:semicolon")]
    [InlineData("Dr.")]
    public void RejectsSentencePunctuation(string raw)
    {
        var act = () => AsrContextTermsParser.Parse(raw);

        act.Should().Throw<ArgumentException>()
            .WithMessage("*punctuation*");
    }

    [Fact]
    public void AllowsDottedUppercaseInitialisms()
    {
        AsrContextTermsParser.Parse("U.S. U.K.").Should().Equal("U.S.", "U.K.");
    }

    [Theory]
    [InlineData("Node.js")]
    [InlineData("v1.2")]
    public void AllowsPeriodsInsideProfessionalTerms(string raw)
    {
        AsrContextTermsParser.Parse(raw).Should().Equal(raw);
    }

    [Fact]
    public void RejectsMoreThanTwentyFourTermsWithoutTruncating()
    {
        var raw = string.Join(' ', Enumerable.Range(1, 25).Select(index => $"term{index}"));

        var act = () => AsrContextTermsParser.Parse(raw);

        act.Should().Throw<ArgumentException>()
            .WithMessage("*24*");
    }

    [Fact]
    public void AllowsExactlyOneHundredSixtyJoinedCharacters()
    {
        var raw = new string('A', 80) + " " + new string('B', 79);

        AsrContextTermsParser.Parse(raw).Should().HaveCount(2);
    }

    [Fact]
    public void RejectsMoreThanOneHundredSixtyJoinedCharacters()
    {
        var raw = new string('A', 80) + " " + new string('B', 80);

        var act = () => AsrContextTermsParser.Parse(raw);

        act.Should().Throw<ArgumentException>()
            .WithMessage("*160*");
    }

    [Fact]
    public void CharacterLimitCountsUnicodeScalarValuesLikeTheBackend()
    {
        var exactlyAtLimit = string.Concat(Enumerable.Repeat("𠮷", 160));
        var overLimit = exactlyAtLimit + "𠮷";

        AsrContextTermsParser.Parse(exactlyAtLimit).Should().Equal(exactlyAtLimit);
        var act = () => AsrContextTermsParser.Parse(overLimit);
        act.Should().Throw<ArgumentException>().WithMessage("*160*");
    }
}
