using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace MediaScout.Controls
{
    /// <summary>
    /// Lays its visible children out down-then-across in a fixed number of equal-width columns, with
    /// the children shared as evenly as possible (the first <c>count % Columns</c> columns get one
    /// extra). Unlike a vertical WrapPanel it needs no fixed height, and unlike a UniformGrid it
    /// keeps related items together in a column rather than reading across the rows. Used for the
    /// Processing Options checkboxes on the Movies and TV Shows settings tabs.
    /// </summary>
    public class ColumnFlowPanel : Panel
    {
        public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
            nameof(Columns), typeof(int), typeof(ColumnFlowPanel),
            new FrameworkPropertyMetadata(3, FrameworkPropertyMetadataOptions.AffectsMeasure, null, CoerceColumns));

        public int Columns
        {
            get => (int)GetValue(ColumnsProperty);
            set => SetValue(ColumnsProperty, value);
        }

        private static object CoerceColumns(DependencyObject d, object baseValue) => Math.Max(1, (int)baseValue);

        /// <summary>The number of children in each column, for <paramref name="count"/> children.</summary>
        public static int[] ColumnSizes(int count, int columns)
        {
            columns = Math.Max(1, columns);
            int[] sizes = new int[columns];
            for (int i = 0; i < columns; i++)
            {
                sizes[i] = (count / columns) + (i < count % columns ? 1 : 0);
            }

            return sizes;
        }

        private List<UIElement> VisibleChildren()
        {
            List<UIElement> visible = [];
            foreach (UIElement child in InternalChildren)
            {
                if (child.Visibility != Visibility.Collapsed)
                {
                    visible.Add(child);
                }
            }

            return visible;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            List<UIElement> children = VisibleChildren();
            int[] sizes = ColumnSizes(children.Count, Columns);
            double columnWidth = double.IsInfinity(availableSize.Width) ? double.PositiveInfinity : availableSize.Width / sizes.Length;

            double tallest = 0;
            double widest = 0;
            int index = 0;
            foreach (int size in sizes)
            {
                double height = 0;
                for (int i = 0; i < size; i++, index++)
                {
                    children[index].Measure(new Size(columnWidth, double.PositiveInfinity));
                    height += children[index].DesiredSize.Height;
                    widest = Math.Max(widest, children[index].DesiredSize.Width);
                }

                tallest = Math.Max(tallest, height);
            }

            double width = double.IsInfinity(columnWidth) ? widest * sizes.Length : availableSize.Width;
            return new Size(width, tallest);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            List<UIElement> children = VisibleChildren();
            int[] sizes = ColumnSizes(children.Count, Columns);
            double columnWidth = finalSize.Width / sizes.Length;

            int index = 0;
            for (int column = 0; column < sizes.Length; column++)
            {
                double y = 0;
                for (int i = 0; i < sizes[column]; i++, index++)
                {
                    UIElement child = children[index];
                    child.Arrange(new Rect(column * columnWidth, y, columnWidth, child.DesiredSize.Height));
                    y += child.DesiredSize.Height;
                }
            }

            return finalSize;
        }
    }
}
