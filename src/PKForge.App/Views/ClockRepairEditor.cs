using PKForge.App.Theme;
using PKForge.App.ViewModels;
using PKForge.Domain;
using PKForge.Engine;

namespace PKForge.App.Views;

/// <summary>
/// Ruby/Sapphire/Emerald clock repair (PKHeX SAV_RTC3), explained in plain words. Writes use
/// <see cref="SaveAction.RepairRtc"/>, which Hardcore mode refuses like every other data edit.
/// </summary>
public static class ClockRepairEditor
{
    private const string Reset = "Reset both clocks (recommended)";
    private const string BerryFix = "Berry fix (move past the 1-year bug)";
    private const string ArmReset = "Let the game ask for the time again";
    private const string Explain = "What do these do?";

    private const SaveAction Action = SaveAction.RepairRtc;

    public static async Task ShowAsync(Grid host, ISaveEngineSession session, BoxBrowserViewModel viewModel)
    {
        while (true)
        {
            var state = ClockRepairService.GetState(session);
            var detail =
                $"Inicio del reloj: {state.Initial}{Environment.NewLine}" +
                $"Última actualización de baya/evento: {state.Elapsed}{Environment.NewLine}" +
                (state.ResetArmed ? "The game's clock reset is on." : "The game's clock reset is off.") +
                Environment.NewLine + "El propio reloj de su emulador (datos RTC de mGBA) no cambia.";
            if (await WorldEventsMenu.BlockedAsync(host, "Clock repair", detail, Action)) return;

            var choice = await EditorMenu.ShowAsync(host, "Clock repair", detail,
                new PadOption(Reset, Accent: UiTokens.Green, IconPath: "restore",
                    Detail: "After a dead battery, or a move to another device."),
                new PadOption(BerryFix, IconPath: "fix", Accent: WorldEventsMenu.Good(state.BerryFixApplied),
                    Detail: "When berries stopped growing after a year."),
                new PadOption(ArmReset, IconPath: "calendar", Accent: WorldEventsMenu.Good(state.ResetArmed)),
                new PadOption(Explain, IconPath: "info"));
            switch (choice)
            {
                case Reset:
                    if (!await WorldEventsMenu.WriteAsync(viewModel, s =>
                        {
                            ClockRepairService.ResetClocks(s);
                            return "Clocks reset: berries and daily events restart from now.";
                        }, Action)) return;
                    break;
                case BerryFix:
                    if (!await WorldEventsMenu.WriteAsync(viewModel, s =>
                        $"Corrección de bayas aplicada: {ClockRepairService.ApplyBerryFix(s).Elapsed}.", Action)) return;
                    break;
                case ArmReset:
                    if (!await WorldEventsMenu.WriteAsync(viewModel, s =>
                        {
                            ClockRepairService.ArmInGameReset(s);
                            return "Reinicio del reloj activado: el juego pregunta la hora del próximo inicio.";
                        }, Action)) return;
                    break;
                case Explain:
                    await EditorMenu.ShowAsync(host, "About the clock",
                        "El juego mantiene dos tiempos: cuándo comenzó su reloj y cuándo avanzaron por última vez las bayas y los eventos diarios. " +
                        "Si el reloj se atrasa, nada crece." +
                        Environment.NewLine + Environment.NewLine +
                        "Reinicie ambos relojes: por una batería agotada o por un guardado movido a otro dispositivo o emulador." +
                        Environment.NewLine + Environment.NewLine +
                        "Solución de bayas: en Ruby y Sapphire, las bayas dejan de crecer después de un año. Esto los pone en marcha nuevamente." +
                        Environment.NewLine + Environment.NewLine +
                        "Dejar que el juego vuelva a pedir la hora: abre la pantalla del reloj propio del juego.",
                        "OK");
                    break;
                default:
                    return;
            }
        }
    }
}
