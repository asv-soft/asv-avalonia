using System.Runtime.ExceptionServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Threading;
using Xunit;

namespace Asv.Avalonia.Test;

public class UiTestScene : IDisposable
{
    public static readonly Uri AvaloniaTheme = new("avares://Asv.Avalonia/Theme.axaml");
    public static readonly Uri GeoMapTheme = new("avares://Asv.Avalonia.GeoMap/Theme.axaml");

    private readonly Application _application;
    private readonly List<StyleInclude> _styles = [];
    private readonly List<IDataTemplate> _dataTemplates = [];
    private readonly HashSet<Window> _openedWindows = [];
    private readonly List<IDisposable> _disposables = [];
    private readonly IDisposable? _windowOpenedSubscription;
    private bool _isDisposed;

    public UiTestScene(
        double width = 800,
        double height = 600,
        object? content = null,
        IEnumerable<Uri>? themes = null,
        bool show = true
    )
    {
        _application = Assert.IsType<Application>(Application.Current, exactMatch: false);
        Window = new Window { Width = width, Height = height };

        try
        {
            if (themes is not null)
            {
                foreach (var theme in themes)
                {
                    AddTheme(theme);
                }
            }

            _windowOpenedSubscription = Window.WindowOpenedEvent.AddClassHandler<Window>(
                (window, _) =>
                {
                    if (!ReferenceEquals(window, Window))
                    {
                        _openedWindows.Add(window);
                    }
                }
            );

            Window.Content = content;

            if (show)
            {
                Show();
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public Window Window { get; }

    public IEnumerable<Window> VisibleOpenedWindows =>
        _openedWindows.Where(window => window.IsVisible);

    public void AddDataTemplate(IDataTemplate template, bool prepend = true)
    {
        if (prepend)
        {
            _application.DataTemplates.Insert(0, template);
        }
        else
        {
            _application.DataTemplates.Add(template);
        }

        _dataTemplates.Add(template);
    }

    public T Track<T>(T disposable)
        where T : IDisposable
    {
        _disposables.Add(disposable);
        return disposable;
    }

    public void Show()
    {
        Window.Show();
        Flush();
    }

    public void Flush()
    {
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
    }

    protected void PressKey(Key key, PhysicalKey physicalKey)
    {
        Window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        Window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
        Dispatcher.UIThread.RunJobs();
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        List<Exception>? errors = null;

        try
        {
            RunCleanup(() => Window.Close(), ref errors);

            foreach (var window in _openedWindows.Where(window => window.IsVisible).ToArray())
            {
                RunCleanup(() => window.Close(), ref errors);
            }
        }
        finally
        {
            if (_windowOpenedSubscription is not null)
            {
                RunCleanup(() => _windowOpenedSubscription.Dispose(), ref errors);
            }

            for (var i = _disposables.Count - 1; i >= 0; i--)
            {
                var disposable = _disposables[i];
                RunCleanup(disposable.Dispose, ref errors);
            }

            foreach (var template in _dataTemplates)
            {
                RunCleanup(() => _application.DataTemplates.Remove(template), ref errors);
            }

            foreach (var style in _styles)
            {
                RunCleanup(() => _application.Styles.Remove(style), ref errors);
            }
        }

        if (errors is { Count: 1 })
        {
            ExceptionDispatchInfo.Capture(errors[0]).Throw();
        }
        else if (errors is { Count: > 1 })
        {
            throw new AggregateException(errors);
        }
    }

    private static void RunCleanup(Action action, ref List<Exception>? errors)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            errors ??= [];
            errors.Add(ex);
        }
    }

    private void AddTheme(Uri source)
    {
        if (_application.Styles.OfType<StyleInclude>().Any(style => style.Source == source))
        {
            return;
        }

        var baseUri = new Uri($"{source.Scheme}://{source.Authority}/");
        var style = new StyleInclude(baseUri) { Source = source };
        _application.Styles.Add(style);
        _styles.Add(style);
    }
}
