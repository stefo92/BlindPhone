using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;

namespace BlindPhone.App;

/// <summary>
/// Il tasto di <i>Rispondi</i> premuto in una finestra che non è la principale.
/// </summary>
/// <remarks>
/// <para>
/// <b>Rispondere non deve dipendere dalla finestra in cui ci si trova</b> (D14 di
/// docs/ANALISI-RUBRICA-PERSONALE.md). L'operatore può essere nella rubrica, o a metà di
/// un contatto personale, mentre il telefono squilla: perché l'opzione che riporta
/// avanti la principale è spenta, perché ci è tornato con ALT+TAB per finire di leggere,
/// o perché Windows ha negato il primo piano. Lì F2, o il tasto a cui è stato spostato
/// <i>Rispondi</i>, porta avanti la principale ed esegue <i>Rispondi</i> come se lo si
/// fosse premuto lì.
/// </para>
/// <para>
/// <b>Solo mentre squilla.</b> Senza una chiamata entrante il tasto passa oltre e la
/// finestra non perde il fuoco: è il comportamento di prima, e nessuno deve trovarsi
/// nella principale per aver premuto un tasto che non faceva niente.
/// </para>
/// <para>
/// <b>Vince sui tasti della finestra.</b> Va chiamata dal gestore della finestra intera,
/// prima di quelli della tabella: se l'operatore ha spostato <i>Rispondi</i> su Control E
/// o su Canc, mentre squilla risponde invece di modificare o eliminare.
/// </para>
/// </remarks>
internal static class RispostaDaUnAltraFinestra
{
    /// <summary>
    /// Risponde dalla principale, se il tasto è quello di <i>Rispondi</i> e c'è una chiamata che squilla.
    /// </summary>
    /// <param name="e">Il tasto premuto.</param>
    /// <param name="profilo">Il profilo dei tasti in uso.</param>
    /// <param name="chiamate">Il gestore delle chiamate.</param>
    /// <returns><c>true</c> se il tasto è stato usato per rispondere.</returns>
    public static bool Prova(KeyEventArgs e, HotkeyProfile profilo, CallSessionManager chiamate)
    {
        if (chiamate.RingingCall is null) return false;

        var modificatori = TastiModificatori.DaWpf(Keyboard.Modifiers);
        var tasto = HotkeyKeyNames.Normalize(
            HotkeyKeyNames.ResolveSystemKey(e.Key.ToString(), e.SystemKey.ToString()));

        if (profilo.Resolve(tasto, modificatori, HotkeyScope.Local) != HotkeyCommand.Answer) return false;

        // Un tasto da solo che non e' un tasto funzione resta al campo di testo, con la
        // stessa regola del campo di composizione: chi ha messo Rispondi su una lettera
        // deve poter continuare a scriverla.
        if (modificatori == HotkeyModifiers.None
            && !HotkeyKeyNames.IsFunctionKey(tasto)
            && Keyboard.FocusedElement is TextBoxBase)
        {
            return false;
        }

        if (Application.Current?.Windows.OfType<MainWindow>().FirstOrDefault() is not { } principale)
        {
            return false;
        }

        e.Handled = true;
        principale.RispondiDaUnAltraFinestra();
        return true;
    }
}
