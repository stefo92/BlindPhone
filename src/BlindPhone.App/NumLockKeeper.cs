using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace BlindPhone.App;

/// <summary>
/// Tiene acceso il blocco numerico finché BlindPhone è in esecuzione e la funzione è attiva.
/// </summary>
/// <remarks>
/// Il tastierino serve a comporre i numeri e a dare i comandi: con il blocco numerico
/// spento i tasti diventano frecce e Home/Fine, e l'operatore non sente niente di strano.
/// Un controllo al secondo basta a rimetterlo a posto subito dopo che qualcuno lo spegne,
/// anche da un altro programma.
/// </remarks>
internal sealed class NumLockKeeper : IDisposable
{
    private const int VkNumLock = 0x90;
    private const uint KeyEventKeyUp = 0x0002;

    private readonly DispatcherTimer _timer;

    public NumLockKeeper()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => EnsureOn();
    }

    /// <summary>Accende o spegne la sorveglianza. Accesa, il blocco numerico si riaccende subito.</summary>
    public void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            EnsureOn();
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    private static void EnsureOn()
    {
        if ((GetKeyState(VkNumLock) & 1) != 0) return;

        keybd_event(VkNumLock, 0x45, 0, UIntPtr.Zero);
        keybd_event(VkNumLock, 0x45, KeyEventKeyUp, UIntPtr.Zero);
    }

    public void Dispose() => _timer.Stop();

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int virtualKey);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte virtualKey, byte scanCode, uint flags, UIntPtr extraInfo);
}
