using CineSeat.WinForms.Theme;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;

namespace CineSeat.WinForms.Controls;

public static class TablePanelExtensions
{
    /// <summary>TablePanel'e otomatik yükseklikli yeni bir satır ekleyip kontrolü o satıra yerleştirir.</summary>
    public static void AddAutoRow(this TablePanel table, Control control, Padding? margin = null)
    {
        if (margin.HasValue)
        {
            control.Margin = margin.Value;
        }

        int rowIndex = table.Rows.Count;
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        table.Controls.Add(control);
        table.SetCell(control, rowIndex, 0);
    }
}

public static class ControlInteraction
{
    /// <summary>Kontrolün ve tüm alt kontrollerinin tıklama/hover olaylarını tek yerde bağlar.</summary>
    public static void Wire(Control root, Action onClick, Action<bool>? onHover = null)
    {
        void Attach(Control control)
        {
            control.Cursor = Cursors.Hand;
            control.Click += (_, _) => onClick();

            if (onHover is not null)
            {
                control.MouseEnter += (_, _) => onHover(true);
                control.MouseLeave += (_, _) =>
                {
                    if (!root.ClientRectangle.Contains(root.PointToClient(Cursor.Position)))
                    {
                        onHover(false);
                    }
                };
            }

            foreach (Control child in control.Controls)
            {
                Attach(child);
            }
        }

        Attach(root);
    }
}

/// <summary>Dikey kaydırılabilir, genişliği görünüm alanına göre ayarlanan sayfa iskeleti.</summary>
public sealed class ScrollablePage : XtraScrollableControl
{
    public TablePanel Content { get; }

    public ScrollablePage()
    {
        Dock = DockStyle.Fill;
        BackColor = CineSeatTheme.BackgroundPrimary;
        AutoScroll = true;
        AutoScrollMargin = Size.Empty;

        Content = new TablePanel
        {
            Location = Point.Empty,
            BackColor = CineSeatTheme.BackgroundPrimary,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        Content.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        Controls.Add(Content);

        SizeChanged += (_, _) => SyncWidth();
        HandleCreated += (_, _) => SyncWidth();
        Content.SizeChanged += (_, _) => ClampScrollHeight();
    }

    public void AddRow(Control control)
    {
        control.Dock = DockStyle.Fill;
        Content.AddAutoRow(control);
        ClampScrollHeight();
    }

    public void ClampScrollHeight(int bottomPadding = 16)
    {
        int maxBottom = 0;
        foreach (Control child in Content.Controls)
        {
            if (child.Visible && child.Bottom > maxBottom)
            {
                maxBottom = child.Bottom;
            }
        }

        int finalHeight = Math.Max(maxBottom, Content.Height);
        if (finalHeight > 0)
        {
            AutoScrollMinSize = new Size(0, finalHeight + bottomPadding);
        }
    }

    private void SyncWidth()
    {
        int viewport = ClientSize.Width;
        if (viewport <= 0)
        {
            return;
        }

        int target = Math.Max(viewport - SystemInformation.VerticalScrollBarWidth - 2, 720);
        if (Content.Width != target)
        {
            Content.MinimumSize = Size.Empty;
            Content.MaximumSize = new Size(target, 0);
            Content.MinimumSize = new Size(target, 0);
            Content.Width = target;
        }

        Content.PerformLayout();
        ClampScrollHeight();
    }
}
