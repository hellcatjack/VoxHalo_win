using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.Tests;

public sealed class SubtitleViewModelTests
{
    [Fact]
    public void UpdatePublishesCurrentDisplayText()
    {
        var viewModel = new SubtitleViewModel();

        viewModel.Update(new SubtitleDisplayModel("God is good", "神是良善的", "English", "Chinese", false));

        viewModel.PrimaryText.Should().Be("God is good");
        viewModel.ReferenceText.Should().Be("神是良善的");
    }
}
