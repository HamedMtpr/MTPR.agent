using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Options;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Options;

public sealed class PricingOptionsTests : UnitTest
{
    private static readonly ModelPrice mini = new(0.15m, 0.6m);
    private static readonly ModelPrice large = new(2.5m, 10m);
    private static readonly ModelPrice family = new(1m, 2m);

    [Fact]
    public void None_Should_KnowNoPrice()
    {
        PricingOptions.None.Models.Should().BeEmpty();
        PricingOptions.None.Currency.Should().Be("USD");
        PricingOptions.None.Find("gpt-4o").Should().BeNull();
    }

    [Fact]
    public void Find_Should_ReturnThePriceUnderTheIdentifier_WhateverItsCase()
    {
        var options = new PricingOptions(new Dictionary<string, ModelPrice> { ["gpt-4o-mini"] = mini, ["gpt-4o"] = large }, "EUR");

        options.Currency.Should().Be("EUR");
        options.Find("gpt-4o-mini").Should().Be(mini);
        options.Find("GPT-4O").Should().Be(large);
    }

    [Fact]
    public void Find_Should_ReturnThePriceUnderTheLongestIdentifierWithAStar_When_NoIdentifierIsEqual()
    {
        var options = new PricingOptions(new Dictionary<string, ModelPrice>
        {
            ["gpt-4o"] = large,
            ["gpt-*"] = family,
            ["gpt-4o-mini*"] = mini
        });

        options.Find("gpt-4o-mini-2026-01-01").Should().Be(mini);
        options.Find("gpt-5").Should().Be(family);
        options.Find("gpt-4o").Should().Be(large);
        options.Find("claude-sonnet").Should().BeNull();
    }

    [Fact]
    public void Constructor_Should_Throw_When_APriceOrTheCurrencyIsNotUsable()
    {
        var blankCurrency = () => new PricingOptions(currency: " ");
        var blankModel = () => new PricingOptions(new Dictionary<string, ModelPrice> { [" "] = mini });
        var missingPrice = () => new PricingOptions(new Dictionary<string, ModelPrice> { ["gpt-4o"] = null! });
        var negativeInput = () => new PricingOptions(new Dictionary<string, ModelPrice> { ["gpt-4o"] = new(-1m, 1m) });
        var negativeOutput = () => new PricingOptions(new Dictionary<string, ModelPrice> { ["gpt-4o"] = new(1m, -1m) });
        var missingModel = () => PricingOptions.None.Find(null!);

        blankCurrency.Should().Throw<ArgumentException>();
        blankModel.Should().Throw<ArgumentException>();
        missingPrice.Should().Throw<ArgumentNullException>();
        negativeInput.Should().Throw<ArgumentOutOfRangeException>();
        negativeOutput.Should().Throw<ArgumentOutOfRangeException>();
        missingModel.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void CostOf_Should_PriceTheTokensByTheMillion()
    {
        mini.CostOf(2_000_000, 500_000).Should().Be(0.6m);
        large.CostOf(1_000, 100).Should().Be(0.0035m);
        mini.CostOf(0, 0).Should().Be(0m);
    }
}
