using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Wbh.App
{
    /// <summary>
    /// Shows or hides its child by animating how much of the child's height it takes up, so
    /// content below slides with it. Used for the zone rows of a country.
    ///
    /// The change is immediate before the element is on screen (no animation at start-up) and
    /// when Windows animation effects are switched off. While fully closed the child is
    /// collapsed, so nothing inside it can take keyboard focus.
    /// </summary>
    internal sealed class Reveal : Decorator
    {
        public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
            nameof(IsOpen),
            typeof(bool),
            typeof(Reveal),
            new FrameworkPropertyMetadata(true, OnIsOpenChanged));

        // 0 = closed, 1 = fully open.
        private static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
            "Progress",
            typeof(double),
            typeof(Reveal),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsMeasure, OnProgressChanged));

        private static readonly Duration AnimationLength = new Duration(TimeSpan.FromMilliseconds(200));

        public Reveal()
        {
            ClipToBounds = true;
        }

        public bool IsOpen
        {
            get => (bool)GetValue(IsOpenProperty);
            set => SetValue(IsOpenProperty, value);
        }

        private double Progress => (double)GetValue(ProgressProperty);

        protected override Size MeasureOverride(Size constraint)
        {
            var child = Child;
            if (child == null)
            {
                return new Size(0, 0);
            }

            child.Measure(new Size(constraint.Width, double.PositiveInfinity));
            return new Size(child.DesiredSize.Width, child.DesiredSize.Height * Progress);
        }

        protected override Size ArrangeOverride(Size arrangeSize)
        {
            // The child keeps its full height; this element clips what is not revealed yet.
            Child?.Arrange(new Rect(0, 0, arrangeSize.Width, Child.DesiredSize.Height));
            return arrangeSize;
        }

        private static void OnIsOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var reveal = (Reveal)d;
            var target = (bool)e.NewValue ? 1.0 : 0.0;
            if (!reveal.IsLoaded || !SystemParameters.ClientAreaAnimation)
            {
                reveal.BeginAnimation(ProgressProperty, null);
                reveal.SetValue(ProgressProperty, target);
                return;
            }

            reveal.BeginAnimation(ProgressProperty, new DoubleAnimation(target, AnimationLength)
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
            });
        }

        private static void OnProgressChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var reveal = (Reveal)d;
            if (reveal.Child != null)
            {
                reveal.Child.Visibility = (double)e.NewValue <= 0 ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        protected override void OnVisualChildrenChanged(DependencyObject visualAdded, DependencyObject visualRemoved)
        {
            base.OnVisualChildrenChanged(visualAdded, visualRemoved);

            // The child may arrive after IsOpen was set (template order).
            if (Child != null)
            {
                Child.Visibility = Progress <= 0 ? Visibility.Collapsed : Visibility.Visible;
            }
        }
    }
}
