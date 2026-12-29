sealed partial class Overlay
{
    readonly Timer roll = new() { Interval = 15 };
    Rectangle target;
    int revealed;
    double progress;
    bool opening;
    long lastFrame;
    void Dismiss()
    {
        roll.Stop();
        progress = 0;
        opening = false;
        Hide();
        Region = null;
    }

    void Animate(bool show)
    {
        if (!show && !Visible)
            return;
        if (!roll.Enabled || opening != show)
            lastFrame = Environment.TickCount64;
        opening = show;
        PositionRoll();
        if (show && !Visible)
            Show();
        if (progress != (show ? 1 : 0))
            roll.Start();
    }

    void AdvanceRoll(long now)
    {
        double step = (now - lastFrame) / (opening ? 440.0 : 320.0);
        lastFrame = now;
        progress = Math.Clamp(progress + (opening ? step : -step), 0, 1);
        if (!opening && progress == 0)
        {
            Dismiss();
            return;
        }
        PositionRoll();
        if (progress == 1 && opening)
            roll.Stop();
    }

    void PositionRoll()
    {
        Bounds = target;
        double eased = progress * progress * (3 - 2 * progress);
        revealed = (int)Math.Round(Height * eased);
        if (revealed < Height)
            Region = new Region(new Rectangle(0, 0, Width, revealed));
        else if (Region != null)
            Region = null;
        Invalidate();
    }

    void PaintRoll(Graphics g)
    {
        if (revealed <= 0 || revealed >= Height)
            return;
        int depth = Math.Min(revealed, Math.Min(28, Height - revealed));
        var rect = new Rectangle(0, revealed - depth, Width, depth);
        using var curl = new System.Drawing.Drawing2D.LinearGradientBrush(rect, Gunmetal, Panel, 90f);
        curl.InterpolationColors = new System.Drawing.Drawing2D.ColorBlend
        {
            Positions = [0f, .14f, .28f, .48f, .67f, .94f, 1f],
            Colors = [Color.Transparent,Color.FromArgb(200,0,0,0),Panel,Color.FromArgb(89,99,107),
                Color.FromArgb(48,55,61),Gunmetal,Color.Black]
        };
        g.FillRectangle(curl, rect);
        using var rim = new Pen(Gold);
        g.DrawLine(rim, 0, revealed - 1, Width, revealed - 1);
    }
}
