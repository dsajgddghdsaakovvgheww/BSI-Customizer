using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

namespace ForgeX.Controls;

public sealed class CurrentLineRenderer : IBackgroundRenderer
{
    private static readonly Brush Fill = new SolidColorBrush(Color.FromArgb(0x16, 0xBA, 0xC3, 0xCE));
    private readonly TextEditor _editor;

    static CurrentLineRenderer() => Fill.Freeze();

    public CurrentLineRenderer(TextEditor editor) => _editor = editor;

    public KnownLayer Layer => KnownLayer.Background;

    public void Draw(TextView textView, DrawingContext dc)
    {
        if (_editor.Document == null || !textView.VisualLinesValid) return;
        int caretLine = _editor.TextArea.Caret.Line;
        if (caretLine < 1 || caretLine > _editor.Document.LineCount) return;
        var line = _editor.Document.GetLineByNumber(caretLine);
        var segment = new TextSegment { StartOffset = line.Offset, Length = Math.Max(1, line.Length) };
        foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
            dc.DrawRectangle(Fill, null, new Rect(rect.X, rect.Y, Math.Max(textView.ActualWidth, rect.Width), rect.Height));
    }
}
