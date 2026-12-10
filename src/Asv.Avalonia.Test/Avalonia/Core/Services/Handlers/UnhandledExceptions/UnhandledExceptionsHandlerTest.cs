using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public class UnhandledExceptionsHandlerTest
{
    [Fact]
    public async Task R3UnhandledException_AfterStop_DoesNotThrow()
    {
        // Arrange
        var previousHandler = ObservableSystem.GetUnhandledExceptionHandler();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var handler = new UnhandledExceptionsHandler(
            Options.Create(new UnhandledExceptionsHandlerOptions()),
            new ShellHost(),
            loggerFactory
        );

        Exception? exception;

        // Act
        try
        {
            try
            {
                await handler.StartAsync(TestContext.Current.CancellationToken);
            }
            finally
            {
                await handler.StopAsync(CancellationToken.None);
            }

            exception = Record.Exception(() =>
                handler.R3UnhandledException(new InvalidOperationException("late R3 exception"))
            );
        }
        finally
        {
            ObservableSystem.RegisterUnhandledExceptionHandler(previousHandler);
        }

        // Assert
        Assert.Null(exception);
        Assert.Same(previousHandler, ObservableSystem.GetUnhandledExceptionHandler());
    }
}
