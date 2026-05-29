using HomeDeck.Core.Actions;
using Microsoft.Extensions.DependencyInjection;

namespace HomeDeck.Actions.BuiltIn;

public static class BuiltInActionsRegistration
{
    /// <summary>
    /// Adds every built-in <see cref="IAction"/> to the DI container so the
    /// host can register them with the <see cref="IActionRegistry"/> on startup.
    /// </summary>
    public static IServiceCollection AddBuiltInActions(this IServiceCollection services)
    {
        services.AddSingleton<IAction, KeyboardHotkeyAction>();
        services.AddSingleton<IAction, DisplayToggleAction>();
        services.AddSingleton<IAction, DisplaySaveSetupAction>();
        services.AddSingleton<IAction, DisplayApplySetupAction>();
        services.AddSingleton<IAction, OpenMonitorSetupsViewAction>();
        services.AddSingleton<IAction, OpenHomeViewAction>();
        services.AddSingleton<IAction, OpenPageAction>();
        services.AddSingleton<IAction, BackPageAction>();
        services.AddSingleton<IAction, ShellLaunchAction>();
        return services;
    }
}
