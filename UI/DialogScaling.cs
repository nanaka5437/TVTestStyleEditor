namespace TVTestStyleEditor.UI;

internal static class DialogScaling
{
    /// <summary>
    /// Scales a dialog laid out in 96-DPI pixels to the current DPI.
    /// Call after all controls have been added; controls added later are not scaled.
    /// </summary>
    public static void Apply(Form form)
    {
        form.SuspendLayout();
        form.AutoScaleDimensions = new SizeF(96f, 96f);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.ResumeLayout(false);
        form.PerformAutoScale();
    }
}
