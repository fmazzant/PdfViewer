using System.Reflection;

namespace PdfViewer.Tests;

/// <summary>A canvas that records every call and property set, in order.</summary>
public class RecordingCanvas : DispatchProxy
{
    public List<(string Name, object?[] Args)> Calls { get; } = [];

    public static (ICanvas Canvas, RecordingCanvas Recorder) Create()
    {
        var canvas = Create<ICanvas, RecordingCanvas>();
        return (canvas, (RecordingCanvas)(object)canvas);
    }

    /// <summary>The arguments of every call to a member, e.g. <c>FillRectangle</c> or <c>set_FillColor</c>.</summary>
    public IEnumerable<object?[]> Of(string name) => Calls.Where(call => call.Name == name).Select(call => call.Args);

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        Calls.Add((targetMethod.Name, args ?? []));
        var type = targetMethod.ReturnType;
        return type != typeof(void) && type.IsValueType ? Activator.CreateInstance(type) : null;
    }
}
