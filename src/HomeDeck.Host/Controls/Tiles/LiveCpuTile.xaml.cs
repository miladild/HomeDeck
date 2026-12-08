using HomeDeck.Host.Services;
using Microsoft.Maui.Graphics;

namespace HomeDeck.Host.Controls.Tiles;

public partial class LiveCpuTile : ContentView
{
    private readonly SparklineDrawable _drawable = new();
    private CpuMonitorService? _cpu;

    public LiveCpuTile()
    {
        InitializeComponent();
        Sparkline.Drawable = _drawable;
        Loaded += (_, _) => Subscribe();
        Unloaded += (_, _) => Unsubscribe();
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Handler is null) Unsubscribe();
        else Subscribe();
    }

    private void Subscribe()
    {
        _cpu ??= IPlatformApplication.Current?.Services.GetService<CpuMonitorService>();
        if (_cpu is null) return;
        _cpu.PropertyChanged -= OnCpuChanged;
        _cpu.PropertyChanged += OnCpuChanged;
        Refresh();
    }

    private void Unsubscribe()
    {
        if (_cpu is not null) _cpu.PropertyChanged -= OnCpuChanged;
    }

    private void OnCpuChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        => Refresh();

    private void Refresh()
    {
        if (_cpu is null) return;
        CpuValueLabel.Text = $"{_cpu.Current:0}%";
        _drawable.Samples = _cpu.Samples;
        Sparkline.Invalidate();
    }
}

internal sealed class SparklineDrawable : IDrawable
{
    public IReadOnlyList<float> Samples { get; set; } = Array.Empty<float>();

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (Samples.Count < 2) return;

        float max = Samples.Max();
        if (max <= 0) max = 1;

        var step = dirtyRect.Width / (Samples.Count - 1);

        var area = new PathF();
        area.MoveTo(0, dirtyRect.Bottom);
        for (int i = 0; i < Samples.Count; i++)
        {
            var x = i * step;
            var y = dirtyRect.Bottom - (Samples[i] / 100f) * dirtyRect.Height;
            area.LineTo(x, y);
        }
        area.LineTo(dirtyRect.Right, dirtyRect.Bottom);
        area.Close();
        canvas.FillColor = Color.FromArgb("#251F3D");
        canvas.FillPath(area);

        var line = new PathF();
        for (int i = 0; i < Samples.Count; i++)
        {
            var x = i * step;
            var y = dirtyRect.Bottom - (Samples[i] / 100f) * dirtyRect.Height;
            if (i == 0) line.MoveTo(x, y); else line.LineTo(x, y);
        }
        canvas.StrokeColor = Color.FromArgb("#A07CFF");
        canvas.StrokeSize  = 1.5f;
        canvas.DrawPath(line);
    }
}
