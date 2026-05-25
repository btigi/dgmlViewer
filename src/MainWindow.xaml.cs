using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DgmlViewer.Models;
using DgmlViewer.Services;
using Microsoft.Msagl.Drawing;
using Microsoft.Win32;
using WpfColor = System.Windows.Media.Color;
using WpfModKeys = System.Windows.Input.ModifierKeys;

namespace DgmlViewer;

public partial class MainWindow : Window
{
    readonly RecentFilesService _recentFiles = new();
    LayoutDirectionOption _orientation = LayoutDirectionOption.TopToBottom;
    bool _muteLayoutMenus;

    DgmlDocument? _doc;
    Graph? _graphModel;
    string? _startupPath;

    readonly Dictionary<string, Border> _nodeTiles = new(StringComparer.Ordinal);
    Border? _highlightedTile;

    string? _searchMemo;
    int _hitIndex = -1;
    readonly List<string> _hitIds = [];

    double _zoom = 1d;

    bool _isPanning;
    Point _panOrigin;
    double _panStartH;
    double _panStartV;

    public MainWindow()
    {
        InitializeComponent();
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Open, (_, _) => PickDgml()));
    }

    public void SetQueuedPath(string raw)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            _startupPath = raw.Trim().Trim('"', '\'');
        }
    }

    void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        ZoomStatus.Text = "Zoom: 100%";
        StatusCounts.Text = "No graph loaded.";
        SyncLayoutMenuChecks();
        RebuildRecentMenu();

        if (!string.IsNullOrEmpty(_startupPath))
        {
            try
            {
                string full = Path.GetFullPath(_startupPath);
                if (File.Exists(full))
                {
                    OpenDgml(full);
                }
            }
            catch
            {
                // :(
            }
        }
    }

    void MainWindow_OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        GraphCanvas.Children.Clear();
    }

    void PickDgml()
    {
        var dlg = new OpenFileDialog
        {
            Filter = "DGML files (*.dgml)|*.dgml|All files (*.*)|*.*",
            Title = "Open DGML graph"
        };

        if (dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FileName))
        {
            OpenDgml(dlg.FileName);
        }
    }

    void OpenDgml(string rawPath)
    {
        try
        {
            var path = Path.GetFullPath(rawPath.Trim());
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("File not found.", path);
            }

            BusyOverlay.Visibility = Visibility.Visible;
            StatusBusy.Text = "Computing layout\u2026";
            StatusBusy.Visibility = Visibility.Visible;

            Dispatcher.InvokeAsync(() =>
            {
                try
                {
                    _doc = DgmlParser.ParseFile(path);
                    Title = $"{Path.GetFileName(path)} \u2013 DGML Viewer";
                    StatusFile.Text = path;
                    ClearHighlight();
                    ComposeGraph();
                    _recentFiles.Add(path);
                    RebuildRecentMenu();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    BusyOverlay.Visibility = Visibility.Collapsed;
                    StatusBusy.Visibility = Visibility.Collapsed;
                }
            }, System.Windows.Threading.DispatcherPriority.Background);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    void ComposeGraph()
    {
        if (_doc == null)
        {
            return;
        }

        var layering = LayoutService.ToLayerDirection(_orientation);
        _graphModel = MsaglGraphFactory.Build(_doc, layering);
        MsaglGraphLayout.Layout(_graphModel);

        var result = WpfDgmlPresenter.Populate(_graphModel, _doc, GraphCanvas, _nodeTiles);

        StatusCounts.Text = string.Format(CultureInfo.CurrentCulture, "Loaded {0} nodes and {1} links", _doc.Nodes.Count, _doc.Links.Count);

        ZoomFit();
    }

    void Menu_Open_Click(object sender, RoutedEventArgs e) => PickDgml();
    void Menu_Exit_Click(object sender, RoutedEventArgs e) => Close();

    void LayoutItem_Checked(object sender, RoutedEventArgs e)
    {
        if (_muteLayoutMenus)
        {
            return;
        }
        if (sender is not MenuItem { IsChecked: true } item)
        {
            return;
        }
        if (item.Tag is not string tag)
        {
            return;
        }

        var next = tag switch
        {
            "Tb" => LayoutDirectionOption.TopToBottom,
            "Bt" => LayoutDirectionOption.BottomToTop,
            "Lr" => LayoutDirectionOption.LeftToRight,
            "Rl" => LayoutDirectionOption.RightToLeft,
            _ => _orientation
        };

        if (next == _orientation)
        {
            return;
        }

        _orientation = next;
        SyncLayoutMenuChecks();

        if (_doc != null)
        {
            ClearHighlight();
            _searchMemo = null;
            _hitIds.Clear();
            _hitIndex = -1;
            ComposeGraph();
        }
    }

    void SyncLayoutMenuChecks()
    {
        _muteLayoutMenus = true;
        LayoutTopBottom.IsChecked = _orientation == LayoutDirectionOption.TopToBottom;
        LayoutBottomTop.IsChecked = _orientation == LayoutDirectionOption.BottomToTop;
        LayoutLeftRight.IsChecked = _orientation == LayoutDirectionOption.LeftToRight;
        LayoutRightLeft.IsChecked = _orientation == LayoutDirectionOption.RightToLeft;
        _muteLayoutMenus = false;
    }

    void ZoomIn_OnClick(object sender, RoutedEventArgs e) => ApplyZoom(_zoom * 1.15);
    void ZoomOut_OnClick(object sender, RoutedEventArgs e) => ApplyZoom(_zoom / 1.15);
    void ZoomFit_OnClick(object sender, RoutedEventArgs e) => ZoomFit();

    void ZoomFit()
    {
        if (_doc == null)
        {
            return;
        }

        GraphScroll.UpdateLayout();
        double vw = GraphScroll.ViewportWidth;
        double vh = GraphScroll.ViewportHeight;
        if (vw < 1)
        {
            vw = ActualWidth - 40;
        }
        if (vh < 1)
        {
            vh = ActualHeight - 120;
        }

        var gw = Math.Max(GraphCanvas.Width, 1);
        var gh = Math.Max(GraphCanvas.Height, 1);
        var fit = Math.Min(vw / gw, vh / gh) * 0.92;

        if (!double.IsFinite(fit) || fit <= 0)
        {
            fit = 1;
        }
        ApplyZoom(Math.Clamp(fit, 0.05, 8.0));
    }

    void ApplyZoom(double scale)
    {
        _zoom = Math.Clamp(scale, 0.05, 8.0);
        GraphZoom.ScaleX = _zoom;
        GraphZoom.ScaleY = _zoom;
        ZoomStatus.Text = string.Format(CultureInfo.CurrentCulture, "Zoom: {0:0.#}%", _zoom * 100);
    }

    void GraphHost_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_doc == null)
        {
            return;
        }

        Point mousePos = e.GetPosition(GraphScroll);
        var relX = (GraphScroll.HorizontalOffset + mousePos.X) / (GraphCanvas.Width * _zoom);
        var relY = (GraphScroll.VerticalOffset + mousePos.Y) / (GraphCanvas.Height * _zoom);

        var factor = e.Delta > 0 ? 1.15 : 1.0 / 1.15;
        var newZoom = Math.Clamp(_zoom * factor, 0.05, 8.0);
        ApplyZoom(newZoom);

        GraphScroll.UpdateLayout();
        GraphScroll.ScrollToHorizontalOffset(relX * GraphCanvas.Width * _zoom - mousePos.X);
        GraphScroll.ScrollToVerticalOffset(relY * GraphCanvas.Height * _zoom - mousePos.Y);

        e.Handled = true;
    }

    void ClearHighlight_OnClick(object sender, RoutedEventArgs e) => ClearHighlight();

    void ClearHighlight()
    {
        if (_highlightedTile != null)
        {
            _highlightedTile.BorderBrush = new System.Windows.Media.SolidColorBrush(WpfColor.FromRgb(82, 82, 82));
            _highlightedTile.BorderThickness = new Thickness(1);
            _highlightedTile = null;
        }
    }

    void SearchBox_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            FindNext_OnClick(sender, e);
            e.Handled = true;
        }
    }

    void FindNext_OnClick(object sender, RoutedEventArgs e)
    {
        if (_doc == null || _graphModel == null)
        {
            return;
        }

        var needle = SearchBox.Text.Trim();
        if (string.IsNullOrEmpty(needle))
        {
            ClearHighlight();
            return;
        }

        if (!string.Equals(needle, _searchMemo, StringComparison.Ordinal))
        {
            _searchMemo = needle;
            _hitIndex = -1;
            _hitIds.Clear();

            var matches = _doc.Nodes
                .Where(n => (n.Label ?? n.Id).Contains(needle, StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n.Label ?? n.Id)
                .Select(n => n.Id)
                .Distinct(StringComparer.Ordinal);

            _hitIds.AddRange(matches);
        }

        if (_hitIds.Count == 0)
        {
            StatusCounts.Text = $"No matches for \"{needle}\".";
            ClearHighlight();
            return;
        }

        ClearHighlight();
        _hitIndex = (_hitIndex + 1) % _hitIds.Count;
        var id = _hitIds[_hitIndex];

        if (_nodeTiles.TryGetValue(id, out var tile))
        {
            tile.BorderBrush = new System.Windows.Media.SolidColorBrush(WpfColor.FromRgb(0, 200, 255));
            tile.BorderThickness = new Thickness(3);
            _highlightedTile = tile;

            double left = Canvas.GetLeft(tile);
            double top = Canvas.GetTop(tile);
            double cx = (left + tile.Width / 2) * _zoom;
            double cy = (top + tile.Height / 2) * _zoom;

            GraphScroll.ScrollToHorizontalOffset(cx - GraphScroll.ViewportWidth / 2);
            GraphScroll.ScrollToVerticalOffset(cy - GraphScroll.ViewportHeight / 2);
        }

        string label = _doc.NodesById.TryGetValue(id, out var dn) ? (dn.Label ?? id) : id;
        StatusCounts.Text = string.Format(CultureInfo.CurrentCulture, "Match {0} of {1}: {2}", _hitIndex + 1, _hitIds.Count, label);
    }

    void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
        {
            return;
        }

        var dgml = files.FirstOrDefault(f => string.Equals(Path.GetExtension(f), ".dgml", StringComparison.OrdinalIgnoreCase));
        dgml ??= files.FirstOrDefault(File.Exists);

        if (dgml != null)
        {
            OpenDgml(dgml);
        }
    }

    void RebuildRecentMenu()
    {
        MenuRecentRoot.Items.Clear();
        var entries = _recentFiles.Read();
        if (entries.Count == 0)
        {
            MenuRecentRoot.Items.Add(new MenuItem { Header = "(Empty)", IsEnabled = false });
            return;
        }
        foreach (string path in entries)
        {
            var captured = path;
            var item = new MenuItem { Header = Path.GetFileName(captured), ToolTip = captured };
            item.Click += (_, _) => OpenDgml(captured);
            MenuRecentRoot.Items.Add(item);
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        var mods = Keyboard.Modifiers;

        if (mods == WpfModKeys.Control && e.Key == Key.F)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (mods == WpfModKeys.Control && e.Key == Key.G)
        {
            ClearHighlight();
            e.Handled = true;
        }
        else if (mods == (WpfModKeys.Control | WpfModKeys.Shift) && e.Key == Key.OemPeriod)
        {
            ZoomIn_OnClick(this, e);
            e.Handled = true;
        }
        else if (mods == (WpfModKeys.Control | WpfModKeys.Shift) && e.Key == Key.OemComma)
        {
            ZoomOut_OnClick(this, e);
            e.Handled = true;
        }
    }

    void GraphSurface_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_doc == null)
        {
            return;
        }

        _isPanning = true;
        _panOrigin = e.GetPosition(GraphSurfaceBorder);
        _panStartH = GraphScroll.HorizontalOffset;
        _panStartV = GraphScroll.VerticalOffset;
        GraphSurfaceBorder.CaptureMouse();
        GraphSurfaceBorder.Cursor = Cursors.Hand;
        e.Handled = true;
    }

    void GraphSurface_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPanning)
        {
            return;
        }

        _isPanning = false;
        GraphSurfaceBorder.ReleaseMouseCapture();
        GraphSurfaceBorder.Cursor = Cursors.Arrow;
        e.Handled = true;
    }

    void GraphSurface_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning)
        {
            return;
        }

        Point current = e.GetPosition(GraphSurfaceBorder);
        double dx = current.X - _panOrigin.X;
        double dy = current.Y - _panOrigin.Y;
        GraphScroll.ScrollToHorizontalOffset(_panStartH - dx);
        GraphScroll.ScrollToVerticalOffset(_panStartV - dy);
    }
}