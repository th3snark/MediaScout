using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using StringList = System.Collections.Generic.List<string>;
using System.Windows.Media;

namespace MediaScout.Tests;

/// <summary>
/// Finds text and controls a shown window cuts off. Three kinds are reported: a <see cref="TextBlock"/> whose text needs more room than
/// it was given and has no ellipsis to say so (a one-line block wider than itself, or a wrapped block taller than itself); an element
/// WPF itself had to clip because its parent gave it less room than it asked for (<see cref="System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip"/>);
/// and a visible control that lies outside the window. Anything inside a <see cref="ScrollViewer"/> that can scroll the direction
/// concerned is fine, because the user can reach it.
/// </summary>
public static class ClipDetector
{
    private const double Slack = 1.5;

    public static StringList Find(Window window)
    {
        window.UpdateLayout();
        StringList found = [];
        Walk(window, window, found);
        window.UpdateLayout();
        return found;
    }

    private static void Walk(DependencyObject node, Window window, StringList found)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(node, i);
            if (child is UIElement { IsVisible: false })
            {
                continue;
            }

            // A DataGrid's, ComboBox's or ScrollViewer's own parts clip on purpose (and are covered by what they hold).
            if (child is FrameworkElement element && element.ActualWidth > 0 && element.ActualHeight > 0)
            {
                Inspect(element, window, found);
            }

            Walk(child, window, found);
        }
    }

    private static void Inspect(FrameworkElement element, Window window, StringList found)
    {
        if (element is TextBlock block)
        {
            string? problem = TextProblem(block);
            if (problem != null && !InsideScrollViewer(block, horizontal: false))
            {
                found.Add($"{Describe(block)}: {problem}");
            }
        }
        else if (element is Panel panel && panel.Children.Count > 1 && !InsideScrollViewer(panel, horizontal: false) && !InsideCell(panel) && panel is not DataGridCellsPanel
            && System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(panel) != null)
        {
            // WPF arranges a panel at the size it asked for when its slot is smaller, and clips it to the slot.
            found.Add($"{Describe(panel)}: its content needs {panel.ActualWidth:F0}x{panel.ActualHeight:F0} but its slot is smaller, so WPF clips it");
        }
        else if (element is Control and not (ScrollViewer or Window or DataGridCell or DataGridRow or DataGridColumnHeader or DataGridColumnHeadersPresenter or DataGridRowHeader or ListBoxItem or ComboBoxItem or TabItem or MenuItem or Frame or ContentControl { Content: not string }))
        {
            if (System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(element) != null && !InsideScrollViewer(element, horizontal: false))
            {
                found.Add($"{Describe(element)}: the layout clips it (it asked for {element.DesiredSize.Width:F0}x{element.DesiredSize.Height:F0} and has {element.ActualWidth:F0}x{element.ActualHeight:F0})");
            }
        }

        if (element is Control and not (ScrollViewer or Window) && IsOutsideWindow(element, window) && !InsideScrollViewer(element, horizontal: false) && !InsidePopup(element))
        {
            found.Add($"{Describe(element)}: lies outside the window");
        }
    }

    private static bool IsOutsideWindow(FrameworkElement element, Window window)
    {
        if (element.TransformToAncestor(window) is not GeneralTransform transform)
        {
            return false;
        }

        Rect bounds = transform.TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        FrameworkElement client = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        return bounds.Right > client.ActualWidth + Slack || bounds.Bottom > client.ActualHeight + Slack || bounds.Left < -Slack || bounds.Top < -Slack;
    }

    private static string? TextProblem(TextBlock block)
    {
        string text = TextOf(block);
        if (text.Length == 0 || block.TextTrimming != TextTrimming.None)
        {
            return null;
        }

        // Ask WPF itself how much room the text wants (all on one line, then wrapped at the width it was given), then put the layout back.
        double width = block.ActualWidth;
        double height = block.ActualHeight;
        bool wraps = block.TextWrapping != TextWrapping.NoWrap;
        double marginX = block.Margin.Left + block.Margin.Right;
        double marginY = block.Margin.Top + block.Margin.Bottom;
        block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Size oneLine = new(block.DesiredSize.Width - marginX, block.DesiredSize.Height - marginY);
        Size wanted = oneLine;
        if (wraps && oneLine.Width > width + Slack)
        {
            block.Measure(new Size(width + Slack + marginX, double.PositiveInfinity));
            wanted = new(block.DesiredSize.Width - marginX, block.DesiredSize.Height - marginY);
        }

        block.InvalidateMeasure();
        if (wraps)
        {
            // Losing most of a line is a clip; a few pixels of line spacing are not visible.
            return wanted.Height > height + (block.FontSize * 1.5) ? $"'{Shorten(text)}' wraps to {wanted.Height:F0}px but the block is {height:F0}px high" : null;
        }

        // A TextBlock draws its overflow into the gap beside it, so a few pixels are only tight; a grid cell cuts it off.
        double allowed = InsideCell(block) ? Slack : 12;
        return wanted.Width > width + allowed ? $"'{Shorten(text)}' needs {wanted.Width:F0}px but the block is {width:F0}px wide, with no ellipsis" : null;
    }

    private static bool InsideCell(DependencyObject element)
    {
        for (DependencyObject? parent = VisualTreeHelper.GetParent(element); parent != null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is DataGridCell)
            {
                return true;
            }
        }

        return false;
    }

    private static string TextOf(TextBlock block)
    {
        if (block.Inlines.Count == 0)
        {
            return block.Text;
        }

        return string.Concat(block.Inlines.Cast<Inline>().Select(InlineText));
    }

    private static string InlineText(Inline inline) => inline switch
    {
        Run run => run.Text,
        Span span => string.Concat(span.Inlines.Cast<Inline>().Select(InlineText)),
        LineBreak => "\n",
        _ => string.Empty,
    };

    private static bool InsideScrollViewer(DependencyObject element, bool horizontal)
    {
        for (DependencyObject? parent = VisualTreeHelper.GetParent(element); parent != null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is ScrollViewer viewer)
            {
                Visibility visibility = horizontal ? viewer.ComputedHorizontalScrollBarVisibility : viewer.ComputedVerticalScrollBarVisibility;
                if (visibility == Visibility.Visible)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool InsidePopup(DependencyObject element)
    {
        for (DependencyObject? parent = VisualTreeHelper.GetParent(element); parent != null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is System.Windows.Controls.Primitives.Popup)
            {
                return true;
            }
        }

        return false;
    }

    private static string Shorten(string text)
    {
        text = text.Replace('\n', ' ');
        return text.Length <= 40 ? text : text[..40] + "...";
    }

    private static string Describe(FrameworkElement element)
    {
        string name = string.IsNullOrEmpty(element.Name) ? string.Empty : $" '{element.Name}'";
        return element.GetType().Name + name;
    }
}
