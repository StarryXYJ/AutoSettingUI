using System.Reflection;
using AutoSettingUI.Extension.Shared;
using NUnit.Framework;

namespace AutoSettingUI.Avalonia12.Tests;

public class DelegateCommandTests
{
    [Test]
    public async Task AsyncCommandObservesTasksAndFailures()
    {
        var pending = new TaskCompletionSource();
        var execution = DelegateCommandRunner.ExecuteAsync((Func<Task>)(() => pending.Task));
        Assert.That(execution.IsCompleted, Is.False);
        pending.SetException(new InvalidOperationException("failure"));
        await execution;

        await DelegateCommandRunner.ExecuteAsync((Func<ValueTask>)(() => ValueTask.FromException(new InvalidOperationException("failure"))));
        var genericPending = new TaskCompletionSource<int>();
        var genericExecution = DelegateCommandRunner.ExecuteAsync((Func<ValueTask<int>>)(() => new ValueTask<int>(genericPending.Task)));
        Assert.That(genericExecution.IsCompleted, Is.False);
        genericPending.SetException(new InvalidOperationException("failure"));
        await genericExecution;
        await DelegateCommandRunner.ExecuteAsync((Func<Task>)(() => throw new InvalidOperationException("failure")));
    }

    [Test]
    public void SynchronousCommandsKeepTheirExistingExceptionBehavior()
    {
        var calls = 0;
        DelegateCommandRunner.Execute((Action)(() => calls++));
        Assert.That(calls, Is.EqualTo(1));
        Assert.Throws<TargetInvocationException>(() => DelegateCommandRunner.Execute((Action)(() => throw new InvalidOperationException())));
    }
}
