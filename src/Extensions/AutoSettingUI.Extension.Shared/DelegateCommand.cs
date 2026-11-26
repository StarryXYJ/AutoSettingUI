using System.Diagnostics;

namespace AutoSettingUI.Extension.Shared;

internal static class DelegateCommandRunner
{
    internal static void Execute(Delegate? command)
    {
        if (command is null) return;
        var returnType = command.Method.ReturnType;
        if (typeof(Task).IsAssignableFrom(returnType) || returnType == typeof(ValueTask) ||
            (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(ValueTask<>)))
            _ = ExecuteAsync(command);
        else
            command.DynamicInvoke();
    }

    internal static async Task ExecuteAsync(Delegate command)
    {
        try
        {
            var result = command.DynamicInvoke();
            if (result is Task task)
                await task;
            else if (result is ValueTask valueTask)
                await valueTask;
            else if (result is not null)
            {
                // Boxed ValueTask<T> has no common interface with ValueTask.
                var asTask = result.GetType().GetMethod(nameof(ValueTask<int>.AsTask))
                    ?? throw new MissingMethodException(result.GetType().FullName, nameof(ValueTask<int>.AsTask));
                await (Task)asTask.Invoke(result, null)!;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Async delegate error: {ex}");
        }
    }
}
