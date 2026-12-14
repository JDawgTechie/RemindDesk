using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SmoothScrolling
{
    internal static class SmoothScrollService
    {
        private sealed class ScrollState
        {
            public double VerticalTarget;
            public double HorizontalTarget;
            public int VerticalGeneration;
            public int HorizontalGeneration;
            public bool VerticalActive;
            public bool HorizontalActive;
        }

        private static readonly ConditionalWeakTable<ScrollViewer, ScrollState> States = new ConditionalWeakTable<ScrollViewer, ScrollState>();
        private static bool initialized;

        private static readonly DependencyProperty AnimatedVerticalOffsetProperty =
            DependencyProperty.RegisterAttached(
                "AnimatedVerticalOffset",
                typeof(double),
                typeof(SmoothScrollService),
                new PropertyMetadata(0d, VerticalOffsetChanged));

        private static readonly DependencyProperty AnimatedHorizontalOffsetProperty =
            DependencyProperty.RegisterAttached(
                "AnimatedHorizontalOffset",
                typeof(double),
                typeof(SmoothScrollService),
                new PropertyMetadata(0d, HorizontalOffsetChanged));

        public static readonly DependencyProperty IsEnabledProperty =
            DependencyProperty.RegisterAttached(
                "IsEnabled",
                typeof(bool),
                typeof(SmoothScrollService),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.Inherits));

        public static void Initialize()
        {
            if (initialized) return;
            initialized = true;
            EventManager.RegisterClassHandler(
                typeof(ScrollViewer),
                UIElement.PreviewMouseWheelEvent,
                new MouseWheelEventHandler(ScrollViewerPreviewMouseWheel));
            EventManager.RegisterClassHandler(
                typeof(ScrollBar),
                ScrollBar.ScrollEvent,
                new ScrollEventHandler(ScrollBarScrolled),
                true);
        }

        public static void SetIsEnabled(DependencyObject element, bool value)
        {
            element.SetValue(IsEnabledProperty, value);
        }

        public static bool GetIsEnabled(DependencyObject element)
        {
            return (bool)element.GetValue(IsEnabledProperty);
        }

        public static ScrollViewer FindScrollViewer(DependencyObject parent)
        {
            if (parent == null) return null;
            ScrollViewer viewer = parent as ScrollViewer;
            if (viewer != null) return viewer;

            int children = VisualTreeHelper.GetChildrenCount(parent);
            for (int index = 0; index < children; index++)
            {
                viewer = FindScrollViewer(VisualTreeHelper.GetChild(parent, index));
                if (viewer != null) return viewer;
            }

            return null;
        }

        public static void ScrollVerticalBy(ScrollViewer viewer, double distance)
        {
            if (viewer == null || viewer.ScrollableHeight <= 0) return;
            ScrollState state = States.GetOrCreateValue(viewer);
            double basis = state.VerticalActive ? state.VerticalTarget : viewer.VerticalOffset;
            AnimateVertical(viewer, Math.Max(0, Math.Min(viewer.ScrollableHeight, basis + distance)), state);
        }

        public static void ScrollHorizontalBy(ScrollViewer viewer, double distance)
        {
            if (viewer == null || viewer.ScrollableWidth <= 0) return;
            ScrollState state = States.GetOrCreateValue(viewer);
            double basis = state.HorizontalActive ? state.HorizontalTarget : viewer.HorizontalOffset;
            AnimateHorizontal(viewer, Math.Max(0, Math.Min(viewer.ScrollableWidth, basis + distance)), state);
        }

        public static void Cancel(ScrollViewer viewer)
        {
            if (viewer == null) return;
            ScrollState state;
            if (!States.TryGetValue(viewer, out state)) return;

            double vertical = viewer.VerticalOffset;
            double horizontal = viewer.HorizontalOffset;
            state.VerticalGeneration++;
            state.HorizontalGeneration++;
            state.VerticalActive = false;
            state.HorizontalActive = false;
            viewer.BeginAnimation(AnimatedVerticalOffsetProperty, null);
            viewer.BeginAnimation(AnimatedHorizontalOffsetProperty, null);
            viewer.SetValue(AnimatedVerticalOffsetProperty, vertical);
            viewer.SetValue(AnimatedHorizontalOffsetProperty, horizontal);
        }

        private static void ScrollViewerPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            ScrollViewer viewer = sender as ScrollViewer;
            if (viewer == null || !GetIsEnabled(viewer) || viewer.ScrollableHeight <= 0 || e.Delta == 0) return;

            ScrollViewer nearest = FindVisualParent<ScrollViewer>(e.OriginalSource as DependencyObject);
            if (nearest != null && !ReferenceEquals(nearest, viewer)) return;

            int lines = SystemParameters.WheelScrollLines;
            if (lines == 0)
            {
                e.Handled = true;
                return;
            }

            double distance = lines < 0
                ? viewer.ViewportHeight * 0.85
                : Math.Max(1, lines) * (viewer.CanContentScroll ? 1 : 16);
            ScrollVerticalBy(viewer, -(e.Delta / 120d) * distance);
            e.Handled = true;
        }

        private static void ScrollBarScrolled(object sender, ScrollEventArgs e)
        {
            ScrollViewer viewer = FindVisualParent<ScrollViewer>(sender as DependencyObject);
            if (viewer != null) Cancel(viewer);
        }

        private static void AnimateVertical(ScrollViewer viewer, double target, ScrollState state)
        {
            double current = viewer.VerticalOffset;
            state.VerticalTarget = target;
            state.VerticalActive = true;
            int generation = ++state.VerticalGeneration;
            viewer.BeginAnimation(AnimatedVerticalOffsetProperty, null);
            viewer.SetValue(AnimatedVerticalOffsetProperty, current);
            DoubleAnimation animation = CreateAnimation(current, target);
            animation.Completed += delegate
            {
                if (generation != state.VerticalGeneration) return;
                viewer.BeginAnimation(AnimatedVerticalOffsetProperty, null);
                viewer.SetValue(AnimatedVerticalOffsetProperty, state.VerticalTarget);
                state.VerticalActive = false;
            };
            viewer.BeginAnimation(AnimatedVerticalOffsetProperty, animation, HandoffBehavior.SnapshotAndReplace);
        }

        private static void AnimateHorizontal(ScrollViewer viewer, double target, ScrollState state)
        {
            double current = viewer.HorizontalOffset;
            state.HorizontalTarget = target;
            state.HorizontalActive = true;
            int generation = ++state.HorizontalGeneration;
            viewer.BeginAnimation(AnimatedHorizontalOffsetProperty, null);
            viewer.SetValue(AnimatedHorizontalOffsetProperty, current);
            DoubleAnimation animation = CreateAnimation(current, target);
            animation.Completed += delegate
            {
                if (generation != state.HorizontalGeneration) return;
                viewer.BeginAnimation(AnimatedHorizontalOffsetProperty, null);
                viewer.SetValue(AnimatedHorizontalOffsetProperty, state.HorizontalTarget);
                state.HorizontalActive = false;
            };
            viewer.BeginAnimation(AnimatedHorizontalOffsetProperty, animation, HandoffBehavior.SnapshotAndReplace);
        }

        private static DoubleAnimation CreateAnimation(double from, double to)
        {
            return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(160))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
        }

        private static void VerticalOffsetChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
        {
            ScrollViewer viewer = element as ScrollViewer;
            if (viewer != null) viewer.ScrollToVerticalOffset((double)e.NewValue);
        }

        private static void HorizontalOffsetChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
        {
            ScrollViewer viewer = element as ScrollViewer;
            if (viewer != null) viewer.ScrollToHorizontalOffset((double)e.NewValue);
        }

        private static T FindVisualParent<T>(DependencyObject element) where T : DependencyObject
        {
            while (element != null)
            {
                T match = element as T;
                if (match != null) return match;
                ContentElement content = element as ContentElement;
                if (content != null)
                {
                    element = ContentOperations.GetParent(content);
                    if (element == null)
                    {
                        FrameworkContentElement frameworkContent = content as FrameworkContentElement;
                        element = frameworkContent == null ? null : frameworkContent.Parent;
                    }
                }
                else
                {
                    element = VisualTreeHelper.GetParent(element);
                }
            }

            return null;
        }
    }
}
