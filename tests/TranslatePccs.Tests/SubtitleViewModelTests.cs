using System.Collections.Specialized;
using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.Tests;

public sealed class SubtitleViewModelTests
{
    [Fact]
    public void RepeatedLiveUpdatesReuseSegmentCollectionsAndReplaceOnlyChangedTail()
    {
        var viewModel = new SubtitleViewModel();
        var primary = Enumerable.Range(0, 24).Select(index => $"translation {index}").ToArray();
        var reference = Enumerable.Range(0, 24).Select(index => $"source {index}").ToArray();
        viewModel.Update(CreateDisplay(primary, reference));
        var primaryCollection = viewModel.PrimarySegments;
        var referenceCollection = viewModel.ReferenceSegments;
        var primaryChanges = new List<NotifyCollectionChangedAction>();
        var referenceChanges = new List<NotifyCollectionChangedAction>();
        var primaryNotifier = primaryCollection.Should().BeAssignableTo<INotifyCollectionChanged>().Subject;
        var referenceNotifier = referenceCollection.Should().BeAssignableTo<INotifyCollectionChanged>().Subject;
        primaryNotifier.CollectionChanged += (_, args) => primaryChanges.Add(args.Action);
        referenceNotifier.CollectionChanged += (_, args) => referenceChanges.Add(args.Action);

        for (var index = 0; index < 1000; index++)
        {
            var nextPrimary = primary.ToArray();
            var nextReference = reference.ToArray();
            nextPrimary[^1] = $"translation live {index}";
            nextReference[^1] = $"source live {index}";
            viewModel.Update(CreateDisplay(nextPrimary, nextReference));
            primary = nextPrimary;
            reference = nextReference;
        }

        viewModel.PrimarySegments.Should().BeSameAs(primaryCollection);
        viewModel.ReferenceSegments.Should().BeSameAs(referenceCollection);
        primaryChanges.Should().HaveCount(1000).And.OnlyContain(action => action == NotifyCollectionChangedAction.Replace);
        referenceChanges.Should().HaveCount(1000).And.OnlyContain(action => action == NotifyCollectionChangedAction.Replace);
    }

    [Fact]
    public void SlidingSubtitleWindowKeepsOverlappingSegmentItems()
    {
        var viewModel = new SubtitleViewModel();
        var initial = Enumerable.Range(0, 24).Select(index => $"segment {index}").ToArray();
        viewModel.Update(CreateDisplay(initial, initial));
        var primaryChanges = new List<NotifyCollectionChangedAction>();
        var referenceChanges = new List<NotifyCollectionChangedAction>();
        ((INotifyCollectionChanged)viewModel.PrimarySegments).CollectionChanged += (_, args) => primaryChanges.Add(args.Action);
        ((INotifyCollectionChanged)viewModel.ReferenceSegments).CollectionChanged += (_, args) => referenceChanges.Add(args.Action);
        var shifted = Enumerable.Range(1, 24).Select(index => $"segment {index}").ToArray();

        viewModel.Update(CreateDisplay(shifted, shifted));

        primaryChanges.Should().Equal(NotifyCollectionChangedAction.Remove, NotifyCollectionChangedAction.Add);
        referenceChanges.Should().Equal(NotifyCollectionChangedAction.Remove, NotifyCollectionChangedAction.Add);
        viewModel.PrimarySegments.Should().Equal(shifted);
        viewModel.ReferenceSegments.Should().Equal(shifted);
    }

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

    private static SubtitleDisplayModel CreateDisplay(string[] primary, string[] reference) =>
        new(
            primary.Length > 1 ? primary[..^1] : [],
            primary.Length > 0 ? primary[^1] : "",
            reference.Length > 0 ? reference[^1] : "",
            "English",
            "Chinese",
            false)
        {
            ReferenceSegments = reference
        };
}
