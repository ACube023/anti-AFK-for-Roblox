using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace AntiAFK;

public partial class PointPickerWindow : Window
{
    private readonly double _initXRatio;
    private readonly double _initYRatio;

    public double SelectedXRatio { get; private set; }
    public double SelectedYRatio { get; private set; }
    public int SelectedPixelX { get; private set; }
    public int SelectedPixelY { get; private set; }

    public PointPickerWindow(double currentXRatio, double currentYRatio, bool isZh)
    {
        InitializeComponent();
        _initXRatio = currentXRatio;
        _initYRatio = currentYRatio;
        SelectedXRatio = currentXRatio;
        SelectedYRatio = currentYRatio;

        if (isZh)
            PickerHintText.Text = "請直接點擊畫面上的目標位置（按 ESC 或右鍵取消）";

        Loaded += (_, _) =>
        {
            double cx = ActualWidth * _initXRatio;
            double cy = ActualHeight * _initYRatio;
            UpdateCrosshair(cx, cy);
            Activate();
            Focus();
        };

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                Close();
            }
        };
    }

    private void UpdateCrosshair(double x, double y)
    {
        double w = Math.Max(1, ActualWidth);
        double h = Math.Max(1, ActualHeight);

        HorizLine.X1 = 0;
        HorizLine.Y1 = y;
        HorizLine.X2 = w;
        HorizLine.Y2 = y;

        VertLine.X1 = x;
        VertLine.Y1 = 0;
        VertLine.X2 = x;
        VertLine.Y2 = h;

        Canvas.SetLeft(TargetRing, x - 10);
        Canvas.SetTop(TargetRing, y - 10);

        double rx = Math.Round(Math.Clamp(x / w, 0.05, 0.95), 3);
        double ry = Math.Round(Math.Clamp(y / h, 0.05, 0.95), 3);
        CoordText.Text = $"({rx:F3}, {ry:F3})";

        double tagX = x + 14 + 110 < w ? x + 14 : x - 115;
        double tagY = y + 14 + 32 < h ? y + 14 : y - 34;
        Canvas.SetLeft(CoordTag, tagX);
        Canvas.SetTop(CoordTag, tagY);
    }

    private void RootGrid_MouseMove(object sender, MouseEventArgs e)
    {
        var pos = e.GetPosition(RootGrid);
        UpdateCrosshair(pos.X, pos.Y);
    }

    private void RootGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var pos = e.GetPosition(RootGrid);
        double w = Math.Max(1, ActualWidth);
        double h = Math.Max(1, ActualHeight);

        SelectedXRatio = Math.Round(Math.Clamp(pos.X / w, 0.05, 0.95), 3);
        SelectedYRatio = Math.Round(Math.Clamp(pos.Y / h, 0.05, 0.95), 3);
        SelectedPixelX = (int)(w * SelectedXRatio);
        SelectedPixelY = (int)(h * SelectedYRatio);

        DialogResult = true;
        Close();
    }

    private void RootGrid_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
