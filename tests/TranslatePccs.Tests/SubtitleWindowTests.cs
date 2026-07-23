using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FluentAssertions;
using TranslatePccs.App;
using TranslatePccs.App.Core;
using TranslatePccs.App.Display;
using TranslatePccs.App.Settings;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.Tests;

public sealed class SubtitleWindowTests
{
    [Fact]
    public void SubtitleWindowStartsAsTransparentNonInteractiveOverlay()
    {
        RunOnSta(() =>
        {
            var window = new SubtitleWindow(new SubtitleViewModel());
            try
            {
                window.AllowsTransparency.Should().BeTrue();
                window.Background.Should().BeSameAs(Brushes.Transparent);
                window.ShowActivated.Should().BeFalse();
                window.IsHitTestVisible.Should().BeFalse();
                window.ShowInTaskbar.Should().BeFalse();
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TransparentOverlayExtendedStyleDoesNotActivateOrCaptureMouse()
    {
        const long wsExTransparent = 0x00000020;
        const long wsExNoActivate = 0x08000000;
        const long wsExToolWindow = 0x00000080;

        var style = SubtitleWindow.AddTransparentOverlayExtendedStyles(new IntPtr(0x100)).ToInt64();

        (style & wsExTransparent).Should().Be(wsExTransparent);
        (style & wsExNoActivate).Should().Be(wsExNoActivate);
        (style & wsExToolWindow).Should().Be(wsExToolWindow);
        (style & 0x100).Should().Be(0x100);
    }

    [Fact]
    public void SubtitleTextUsesVectorReadabilityWithoutBitmapEffects()
    {
        RunOnSta(() =>
        {
            var window = new SubtitleWindow(new SubtitleViewModel());
            try
            {
                var primaryStyle = window.FindResource("PrimarySubtitleSegmentTextStyle").Should().BeOfType<Style>().Subject;
                var referenceStyle = window.FindResource("ReferenceSubtitleSegmentTextStyle").Should().BeOfType<Style>().Subject;
                var primaryItems = window.FindName("PrimarySubtitleItemsControl").Should().BeOfType<ItemsControl>().Subject;
                var referenceItems = window.FindName("ReferenceSubtitleItemsControl").Should().BeOfType<ItemsControl>().Subject;
                var primaryTemplateRoot = primaryItems.ItemTemplate.LoadContent().Should().BeOfType<OutlinedSubtitleTextBlock>().Subject;
                var referenceTemplateRoot = referenceItems.ItemTemplate.LoadContent().Should().BeOfType<OutlinedSubtitleTextBlock>().Subject;

                GetBrushColor(GetStyleSetter<Brush>(primaryStyle, TextBlock.ForegroundProperty)).Should().Be(Colors.White);
                GetBrushColor(GetStyleSetter<Brush>(referenceStyle, TextBlock.ForegroundProperty)).Should().Be(Color.FromRgb(0xF4, 0xF4, 0xF4));
                GetOptionalStyleSetter<Effect>(primaryStyle, TextBlock.EffectProperty).Should().BeNull();
                GetOptionalStyleSetter<Effect>(referenceStyle, TextBlock.EffectProperty).Should().BeNull();
                primaryTemplateRoot.Effect.Should().BeNull();
                referenceTemplateRoot.Effect.Should().BeNull();
                primaryTemplateRoot.OutlineThickness.Should().BeGreaterThan(0);
                referenceTemplateRoot.OutlineThickness.Should().BeGreaterThan(0);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void SubtitleItemsUseOutlinedTextForLightBackgroundReadability()
    {
        RunOnSta(() =>
        {
            var window = new SubtitleWindow(new SubtitleViewModel());
            try
            {
                var primaryItems = window.FindName("PrimarySubtitleItemsControl").Should().BeOfType<ItemsControl>().Subject;
                var referenceItems = window.FindName("ReferenceSubtitleItemsControl").Should().BeOfType<ItemsControl>().Subject;
                var primaryTemplateRoot = primaryItems.ItemTemplate.LoadContent();
                var referenceTemplateRoot = referenceItems.ItemTemplate.LoadContent();

                window.FindResource("SubtitleOutlineBrush").Should().BeOfType<SolidColorBrush>()
                    .Which.Color.Should().Be(Color.FromArgb(0xE6, 0x00, 0x00, 0x00));
                primaryTemplateRoot.Should().BeOfType<OutlinedSubtitleTextBlock>();
                referenceTemplateRoot.Should().BeOfType<OutlinedSubtitleTextBlock>();
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void OutlinedSubtitleTextRendersStrokeWithoutBackgroundPanel()
    {
        RunOnSta(() =>
        {
            const int width = 720;
            const int height = 140;
            var surface = new Grid
            {
                Width = width,
                Height = height,
                Background = Brushes.White
            };
            var subtitle = new OutlinedSubtitleTextBlock
            {
                Text = "In the beginning was the Word, and the Word was with God.",
                Width = 680,
                Margin = new Thickness(20, 24, 20, 0),
                FontSize = 38,
                LineHeight = 46,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                OutlineBrush = new SolidColorBrush(Color.FromArgb(0xE6, 0x00, 0x00, 0x00)),
                OutlineThickness = 1.8,
                TextAlignment = TextAlignment.Left,
                TextWrapping = TextWrapping.Wrap
            };
            surface.Children.Add(subtitle);

            surface.Measure(new Size(width, height));
            surface.Arrange(new Rect(0, 0, width, height));
            surface.UpdateLayout();

            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(surface);
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(pixels, width * 4, 0);

            var darkPixels = 0;
            for (var i = 0; i < pixels.Length; i += 4)
            {
                var blue = pixels[i];
                var green = pixels[i + 1];
                var red = pixels[i + 2];
                var alpha = pixels[i + 3];
                if (alpha > 200 && red < 90 && green < 90 && blue < 90)
                {
                    darkPixels++;
                }
            }

            darkPixels.Should().BeGreaterThan(300);
            darkPixels.Should().BeLessThan(width * height / 10);
        });
    }

    [Fact]
    public void OutlinedSubtitleTextReusesGeometryWhenTextAndLayoutAreUnchanged()
    {
        RunOnSta(() =>
        {
            var subtitle = new OutlinedSubtitleTextBlock
            {
                Text = "Repeated subtitle text should not rebuild glyph geometry every frame.",
                Width = 640,
                FontSize = 32,
                LineHeight = 40,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                OutlineBrush = Brushes.Black,
                OutlineThickness = 1.6,
                TextAlignment = TextAlignment.Left,
                TextWrapping = TextWrapping.Wrap
            };

            subtitle.Measure(new Size(640, 120));
            subtitle.Arrange(new Rect(0, 0, 640, 120));
            subtitle.UpdateLayout();
            RenderElement(subtitle, 640, 120);
            var firstGeometry = subtitle.CachedGeometry;

            RenderElement(subtitle, 640, 120);

            firstGeometry.Should().NotBeNull();
            subtitle.CachedGeometry.Should().BeSameAs(firstGeometry);
        });
    }

    [Fact]
    public void PrimarySubtitleTypographyFitsMoreTextPerLine()
    {
        RunOnSta(() =>
        {
            var window = new SubtitleWindow(new SubtitleViewModel());
            try
            {
                var scrollViewer = window.FindName("PrimarySubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;
                var primaryStyle = window.FindResource("PrimarySubtitleSegmentTextStyle").Should().BeOfType<Style>().Subject;

                GetStyleSetter<FontWeight>(primaryStyle, TextBlock.FontWeightProperty).Should().Be(FontWeights.SemiBold);
                GetStyleSetter<TextWrapping>(primaryStyle, TextBlock.TextWrappingProperty).Should().Be(TextWrapping.Wrap);
                scrollViewer.Height.Should().Be(AppSettings.DefaultTopTranslationAreaHeight);
                GetStyleSetter<TextAlignment>(primaryStyle, TextBlock.TextAlignmentProperty).Should().Be(TextAlignment.Left);
                GetStyleSetter<bool>(primaryStyle, UIElement.ClipToBoundsProperty).Should().BeTrue();
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void PrimarySubtitleUsesSegmentedScrollLayoutToPreventHorizontalReflow()
    {
        RunOnSta(() =>
        {
            var window = new SubtitleWindow(new SubtitleViewModel());
            try
            {
                var scrollViewer = window.FindName("PrimarySubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;
                var itemsControl = window.FindName("PrimarySubtitleItemsControl").Should().BeOfType<ItemsControl>().Subject;

                scrollViewer.Height.Should().Be(AppSettings.DefaultTopTranslationAreaHeight);
                scrollViewer.VerticalScrollBarVisibility.Should().Be(ScrollBarVisibility.Hidden);
                scrollViewer.HorizontalScrollBarVisibility.Should().Be(ScrollBarVisibility.Disabled);
                scrollViewer.CanContentScroll.Should().BeFalse();
                BindingOperations.GetBindingExpression(itemsControl, ItemsControl.ItemsSourceProperty).Should().NotBeNull();
                Grid.GetRow(scrollViewer).Should().Be(0);
                scrollViewer.VerticalAlignment.Should().Be(VerticalAlignment.Top);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void PrimarySubtitleLayoutCanBeAppliedAtRuntime()
    {
        RunOnSta(() =>
        {
            var viewModel = new SubtitleViewModel();
            var window = new SubtitleWindow(viewModel);
            try
            {
                var scrollViewer = window.FindName("PrimarySubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;
                var reference = window.FindName("ReferenceSubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;

                window.ApplyPrimarySubtitleLayout(420, 28, 156, "#FFD966");

                scrollViewer.Height.Should().Be(420);
                scrollViewer.Margin.Top.Should().Be(156);
                viewModel.PrimarySubtitleFontSize.Should().Be(28);
                viewModel.PrimarySubtitleLineHeight.Should().Be(34);
                viewModel.PrimarySubtitleColor.Should().Be("#FFD966");
                window.IsHitTestVisible.Should().BeFalse();
                window.Background.Should().BeSameAs(Brushes.Transparent);
                reference.Height.Should().Be(AppSettings.DefaultRecognitionSubtitleAreaHeight);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TargetSubtitleUsesSingleContinuousTextBlockAboveReference()
    {
        RunOnSta(() =>
        {
            var window = new SubtitleWindow(new SubtitleViewModel());
            try
            {
                var primary = window.FindName("PrimarySubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;
                var reference = window.FindName("ReferenceSubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;
                var parent = primary.Parent.Should().BeOfType<Grid>().Subject;

                window.FindName("PrimarySubtitleText").Should().BeNull();
                window.FindName("ActivePrimarySubtitleText").Should().BeNull();
                window.FindName("StablePrimarySubtitleText").Should().BeNull();
                reference.Parent.Should().BeSameAs(parent);
                Grid.GetRow(primary).Should().BeLessThan(Grid.GetRow(reference));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TargetSubtitleIsAnchoredNearTopAndReferenceSubtitleNearBottom()
    {
        RunOnSta(() =>
        {
            var window = new SubtitleWindow(new SubtitleViewModel());
            try
            {
                var primary = window.FindName("PrimarySubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;
                var reference = window.FindName("ReferenceSubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;
                var layout = primary.Parent.Should().BeOfType<Grid>().Subject;

                reference.Parent.Should().BeSameAs(layout);
                layout.RowDefinitions.Should().HaveCount(3);
                layout.RowDefinitions[0].Height.GridUnitType.Should().Be(GridUnitType.Auto);
                layout.RowDefinitions[1].Height.GridUnitType.Should().Be(GridUnitType.Star);
                layout.RowDefinitions[2].Height.GridUnitType.Should().Be(GridUnitType.Auto);
                Grid.GetRow(primary).Should().Be(0);
                Grid.GetRow(reference).Should().Be(2);
                primary.VerticalAlignment.Should().Be(VerticalAlignment.Top);
                reference.VerticalAlignment.Should().Be(VerticalAlignment.Bottom);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void ReferenceSubtitleUsesScrollableLeftAlignedSegmentLayout()
    {
        RunOnSta(() =>
        {
            var window = new SubtitleWindow(new SubtitleViewModel());
            try
            {
                var scrollViewer = window.FindName("ReferenceSubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;
                var itemsControl = window.FindName("ReferenceSubtitleItemsControl").Should().BeOfType<ItemsControl>().Subject;
                var referenceStyle = window.FindResource("ReferenceSubtitleSegmentTextStyle").Should().BeOfType<Style>().Subject;

                scrollViewer.Parent.Should().BeOfType<Grid>();
                Grid.GetRow(scrollViewer).Should().Be(2);
                scrollViewer.Height.Should().Be(AppSettings.DefaultRecognitionSubtitleAreaHeight);
                scrollViewer.Margin.Bottom.Should().Be(AppSettings.DefaultRecognitionSubtitleBottomOffset);
                scrollViewer.VerticalAlignment.Should().Be(VerticalAlignment.Bottom);
                scrollViewer.VerticalScrollBarVisibility.Should().Be(ScrollBarVisibility.Hidden);
                scrollViewer.HorizontalScrollBarVisibility.Should().Be(ScrollBarVisibility.Disabled);
                BindingOperations.GetBindingExpression(itemsControl, ItemsControl.ItemsSourceProperty).Should().NotBeNull();
                GetStyleSetter<TextAlignment>(referenceStyle, TextBlock.TextAlignmentProperty).Should().Be(TextAlignment.Left);
                GetStyleSetter<TextWrapping>(referenceStyle, TextBlock.TextWrappingProperty).Should().Be(TextWrapping.Wrap);
                GetStyleSetter<FontWeight>(referenceStyle, TextBlock.FontWeightProperty).Should().Be(FontWeights.SemiBold);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void ReferenceSubtitleLayoutCanBeAppliedAtRuntime()
    {
        RunOnSta(() =>
        {
            var viewModel = new SubtitleViewModel();
            var window = new SubtitleWindow(viewModel);
            try
            {
                var reference = window.FindName("ReferenceSubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;

                window.ApplyReferenceSubtitleLayout(132, 21, 88, "#8FE8FF");

                reference.Height.Should().Be(132);
                reference.Margin.Bottom.Should().Be(88);
                viewModel.ReferenceSubtitleAreaHeight.Should().Be(132);
                viewModel.ReferenceSubtitleFontSize.Should().Be(21);
                viewModel.ReferenceSubtitleLineHeight.Should().Be(28);
                viewModel.ReferenceSubtitleBottomOffset.Should().Be(88);
                viewModel.ReferenceSubtitleColor.Should().Be("#8FE8FF");
                window.IsHitTestVisible.Should().BeFalse();
                window.Background.Should().BeSameAs(Brushes.Transparent);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void RepeatedReferenceLayoutChangesCoalescePendingScrollRequests()
    {
        RunOnSta(() =>
        {
            var window = new SubtitleWindow(new SubtitleViewModel());
            var postedBackgroundOperations = 0;
            DispatcherHookEventHandler handler = (_, args) =>
            {
                if (args.Operation.Priority == DispatcherPriority.Background)
                {
                    postedBackgroundOperations++;
                }
            };

            try
            {
                DrainDispatcher();
                Dispatcher.CurrentDispatcher.Hooks.OperationPosted += handler;

                for (var index = 0; index < 10; index++)
                {
                    window.ApplyReferenceSubtitleLayout(96 + index, 24, 0, "#F4F4F4");
                }

                postedBackgroundOperations.Should().Be(1);
            }
            finally
            {
                Dispatcher.CurrentDispatcher.Hooks.OperationPosted -= handler;
                window.Close();
            }
        });
    }

    [Fact]
    public void LiveReferenceUpdateKeepsStableSubtitleItemContainers()
    {
        RunOnSta(() =>
        {
            var viewModel = new SubtitleViewModel();
            var initialSegments = Enumerable.Range(0, 24).Select(index => $"source {index}").ToArray();
            viewModel.Update(new SubtitleDisplayModel(
                [],
                "",
                initialSegments[^1],
                "English",
                "Chinese",
                false)
            {
                ReferenceSegments = initialSegments
            });
            var window = new SubtitleWindow(viewModel)
            {
                Width = 1280,
                Height = 720
            };

            try
            {
                window.Show();
                DrainDispatcher();
                window.Measure(new Size(1280, 720));
                window.Arrange(new Rect(0, 0, 1280, 720));
                window.UpdateLayout();
                var items = window.FindName("ReferenceSubtitleItemsControl").Should().BeOfType<ItemsControl>().Subject;
                var firstStableContainer = items.ItemContainerGenerator.ContainerFromIndex(0);
                firstStableContainer.Should().NotBeNull();
                var nextSegments = initialSegments.ToArray();
                nextSegments[^1] = "updated live source";

                viewModel.Update(new SubtitleDisplayModel(
                    [],
                    "",
                    nextSegments[^1],
                    "English",
                    "Chinese",
                    false)
                {
                    ReferenceSegments = nextSegments
                });
                window.UpdateLayout();

                items.ItemContainerGenerator.ContainerFromIndex(0)
                    .Should().BeSameAs(firstStableContainer);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Theory]
    [InlineData(DisplayMode.FullScreen)]
    [InlineData(DisplayMode.Overlay)]
    public void PlaceOnMonitorKeepsSubtitleWindowTransparent(DisplayMode mode)
    {
        RunOnSta(() =>
        {
            var window = new SubtitleWindow(new SubtitleViewModel());
            try
            {
                var monitor = new MonitorInfo(@"\\.\DISPLAY1", "Primary", 10, 20, 1920, 1080, true);

                window.PlaceOnMonitor(monitor, mode);

                window.Left.Should().Be(10);
                window.Top.Should().Be(20);
                window.Width.Should().Be(1920);
                window.Height.Should().Be(1080);
                window.Background.Should().BeSameAs(Brushes.Transparent);
                window.Topmost.Should().BeTrue();
                window.ShowActivated.Should().BeFalse();
                window.IsHitTestVisible.Should().BeFalse();
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static void RunOnSta(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (exception is not null)
        {
            throw exception;
        }
    }

    private static void DrainDispatcher()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            new Action(() => frame.Continue = false),
            DispatcherPriority.Background);
        Dispatcher.PushFrame(frame);
    }

    private static void RenderElement(Visual visual, int width, int height)
    {
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
    }

    private static Color GetBrushColor(Brush brush) =>
        brush.Should().BeOfType<SolidColorBrush>().Subject.Color;

    private static T? GetOptionalStyleSetter<T>(Style style, DependencyProperty property)
        where T : class
    {
        foreach (var setter in style.Setters.OfType<Setter>())
        {
            if (setter.Property == property)
            {
                return setter.Value.Should().BeAssignableTo<T>().Subject;
            }
        }

        return null;
    }

    private static T GetStyleSetter<T>(Style style, DependencyProperty property)
    {
        foreach (var setter in style.Setters.OfType<Setter>())
        {
            if (setter.Property == property)
            {
                return setter.Value.Should().BeAssignableTo<T>().Subject;
            }
        }

        throw new InvalidOperationException($"Style does not define setter for {property.Name}.");
    }
}
