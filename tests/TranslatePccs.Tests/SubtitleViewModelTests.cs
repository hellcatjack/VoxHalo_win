using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.Tests;

public sealed class SubtitleViewModelTests
{
    [Fact]
    public void UpdatePublishesStructuredDisplayText()
    {
        var viewModel = new SubtitleViewModel();

        viewModel.Update(new SubtitleDisplayModel(
            ["God is good"],
            "All the time",
            "Reference line",
            "English",
            "Chinese",
            false)
        {
            ReferenceSegments = ["Reference first", "Reference live"]
        });

        viewModel.StablePrimaryText.Should().Be("God is good");
        viewModel.ActivePrimaryText.Should().Be("All the time");
        viewModel.PrimaryText.Should().Be("God is good All the time");
        viewModel.PrimarySegments.Should().Equal("God is good", "All the time");
        viewModel.PrimaryText.Should().NotContain(Environment.NewLine);
        viewModel.ReferenceText.Should().Be("Reference line");
        viewModel.ReferenceSegments.Should().Equal("Reference first", "Reference live");
    }

    [Fact]
    public void UpdateRaisesIndependentStructuredSubtitleNotifications()
    {
        var viewModel = new SubtitleViewModel();
        var changedProperties = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        viewModel.Update(new SubtitleDisplayModel(
            ["Stable line"],
            "Active line",
            "Reference line",
            "English",
            "Chinese",
            false)
        {
            ReferenceSegments = ["Reference line"]
        });

        changedProperties.Should().Contain(nameof(SubtitleViewModel.StablePrimaryText));
        changedProperties.Should().Contain(nameof(SubtitleViewModel.ActivePrimaryText));
        changedProperties.Should().Contain(nameof(SubtitleViewModel.PrimaryText));
        changedProperties.Should().Contain(nameof(SubtitleViewModel.PrimarySegments));
        changedProperties.Should().Contain(nameof(SubtitleViewModel.ReferenceText));
        changedProperties.Should().Contain(nameof(SubtitleViewModel.ReferenceSegments));
    }

    [Fact]
    public void ReferenceOnlyUpdateDoesNotNotifyUnchangedPrimarySubtitleProperties()
    {
        var viewModel = new SubtitleViewModel();
        viewModel.Update(new SubtitleDisplayModel(
            ["Stable target"],
            "Active target",
            "Reference one",
            "English",
            "Chinese",
            false)
        {
            ReferenceSegments = ["Reference one"]
        });

        var changedProperties = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        viewModel.Update(new SubtitleDisplayModel(
            ["Stable target"],
            "Active target",
            "Reference two",
            "English",
            "Chinese",
            false)
        {
            ReferenceSegments = ["Reference two"]
        });

        changedProperties.Should().NotContain(nameof(SubtitleViewModel.StablePrimaryText));
        changedProperties.Should().NotContain(nameof(SubtitleViewModel.ActivePrimaryText));
        changedProperties.Should().NotContain(nameof(SubtitleViewModel.PrimaryText));
        changedProperties.Should().NotContain(nameof(SubtitleViewModel.PrimarySegments));
        changedProperties.Should().Contain(nameof(SubtitleViewModel.ReferenceText));
        changedProperties.Should().Contain(nameof(SubtitleViewModel.ReferenceSegments));
    }

    [Fact]
    public void DisplayModelReusesMaterializedPrimarySegmentsForRepeatedReads()
    {
        var display = new SubtitleDisplayModel(
            ["  Stable\r\n target  "],
            " Active\t target ",
            "",
            "English",
            "Chinese",
            false);

        var firstRead = display.PrimarySegments;
        var secondRead = display.PrimarySegments;

        firstRead.Should().Equal("Stable target", "Active target");
        secondRead.Should().BeSameAs(firstRead);
    }
}
