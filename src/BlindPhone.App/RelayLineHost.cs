using BlindPhone.Audio;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using BlindPhone.Infrastructure;
using BlindPhone.Telephony;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BlindPhone.App;

/// <summary>
/// L'interno d'appoggio dell'attesa su occupato: un secondo interno che BlindPhone
/// registra sullo stesso centralino, su cui i clienti aspettano il collega.
/// </summary>
/// <remarks>
/// <para>
/// <b>È un secondo motore telefonico</b>, con le impostazioni dell'account in uso tranne
/// interno, credenziali e porta locale, che il tecnico scrive nella scheda «Attesa su
/// occupato». Nessuna delle sue chiamate apre microfono o cuffia: è una linea di
/// servizio (vedi <see cref="SipTelephonyEngine.ServiceLine"/>).
/// </para>
/// <para>
/// <b>Parte solo se serve</b>: con la modalità Appoggio o Auto e l'interno compilato.
/// Con le altre modalità non si registra niente, e il centralino non vede un interno in
/// più.
/// </para>
/// <para>
/// <b>Non si riavvia con clienti a bordo.</b> Cambiare le impostazioni mentre qualcuno
/// aspetta sull'appoggio lo farebbe cadere: la modifica si applica quando l'appoggio è
/// vuoto.
/// </para>
/// </remarks>
public sealed class RelayLineHost : IRelayLine, IAsyncDisposable
{
    private readonly IServiceProvider _services;
    private readonly SettingsService _settingsService;
    private readonly ILogger<RelayLineHost> _log;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private SipTelephonyEngine? _engine;
    private string? _appliedKey;
    private bool _pending;

    /// <summary>Crea il gestore, senza avviare niente.</summary>
    /// <param name="services">Contenitore dei servizi, per costruire il motore.</param>
    /// <param name="settingsService">Impostazioni e segreti.</param>
    /// <param name="logger">Registro diagnostico.</param>
    public RelayLineHost(IServiceProvider services, SettingsService settingsService, ILogger<RelayLineHost> logger)
    {
        _services = services;
        _settingsService = settingsService;
        _log = logger;
    }

    /// <summary>Chi sa se sull'appoggio c'è qualcuno: finché sì, il motore non si sostituisce.</summary>
    public Func<bool> HasCustomers { get; set; } = () => false;

    /// <inheritdoc />
    public ITelephonyEngine? Engine => _engine;

    /// <inheritdoc />
    public string? Extension { get; private set; }

    /// <inheritdoc />
    public bool IsReady => _engine?.RegistrationState.IsReachable == true;

    /// <summary>Come sta l'interno d'appoggio, per la scheda delle impostazioni e la diagnostica.</summary>
    public string Status => _engine is null
        ? "non attivo"
        : IsReady
            ? $"registrato come {Extension}"
            : $"{Extension} non registrato: {_engine.RegistrationState.FailureReason ?? "in attesa del centralino"}";

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <summary>
    /// Avvia, sostituisce o ferma l'interno d'appoggio secondo le impostazioni.
    /// </summary>
    /// <param name="settings">Impostazioni correnti.</param>
    public async Task ApplyAsync(AppSettings settings)
    {
        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            var wanted = BuildOptions(settings);
            var key = wanted is null ? null : Describe(wanted, settings);

            if (key == _appliedKey && (_engine is not null) == (wanted is not null))
            {
                _pending = false;
                return;
            }

            if (_engine is not null && HasCustomers())
            {
                _pending = true;
                _log.LogInformation("Interno d'appoggio: modifica rimandata, ci sono clienti in attesa");
                return;
            }

            _pending = false;
            await StopAsync().ConfigureAwait(false);
            _appliedKey = key;

            if (wanted is null) return;

            var engine = new SipTelephonyEngine(
                wanted,
                _services.GetRequiredService<NAudioEngine>(),
                App.BuildAudioTuning(settings),
                _services.GetRequiredService<IClock>(),
                _services.GetRequiredService<ILogger<SipTelephonyEngine>>(),
                _services.GetRequiredService<ILogger<SipAudioEndPoint>>(),
                _services.GetRequiredService<ILogger<SipPresenceSource>>(),
                _services.GetRequiredService<ILogger<SipOptionsProbe>>(),
                _services.GetRequiredService<CertificateTrustService>(),
                messageWaitingLogger: _services.GetRequiredService<ILogger<SipMessageWaitingSource>>(),
                instantMessagingLogger: _services.GetRequiredService<ILogger<SipInstantMessaging>>())
            {
                ServiceLine = true,
            };

            engine.RegistrationStateChanged += OnRegistrationChanged;

            _engine = engine;
            Extension = settings.ColleagueWait.Relay.Extension.Trim();

            try
            {
                await engine.StartAsync(CancellationToken.None).ConfigureAwait(false);
                _log.LogInformation("Interno d'appoggio avviato");
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Avvio dell'interno d'appoggio non riuscito");
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Riprova una modifica rimandata, quando l'appoggio si è svuotato.</summary>
    public void RetryPending()
    {
        if (!_pending || HasCustomers()) return;
        _ = ApplyAsync(_settingsService.Current);
    }

    private SipAccountOptions? BuildOptions(AppSettings settings)
    {
        var wait = settings.ColleagueWait;
        if (wait.Mode is not (WaitMode.Appoggio or WaitMode.Auto)) return null;
        if (!wait.Relay.IsConfigured) return null;

        var account = settings.ActiveSipAccount;
        if (!account.IsUsable) return null;

        var relay = wait.Relay;
        var extension = relay.Extension.Trim();

        return App.BuildAccountOptions(account, _settingsService) with
        {
            Name = "Appoggio",
            DisplayName = "Attesa",
            OutboundCallerId = string.Empty,
            Username = extension,
            AuthId = string.IsNullOrWhiteSpace(relay.AuthId) ? extension : relay.AuthId.Trim(),

            // Legata al centralino dell'account, come le password degli account: un
            // registrar cambiato non la riceve.
            Password = _settingsService.Secrets.GetForHost(
                RelayExtensionSettings.PasswordKey,
                account.EffectiveRegistrar,
                "la password dell'interno d'appoggio"),
            LocalPort = Math.Max(0, relay.LocalPort),
            BackupRegistrar = null,
            BackupPassword = string.Empty,
        };
    }

    private string Describe(SipAccountOptions options, AppSettings settings)
        => string.Join(
            '|',
            options.Username,
            options.AuthId,
            options.Domain,
            options.Registrar,
            options.OutboundProxy,
            options.Transport,
            options.LocalPort,
            options.Password.GetHashCode(StringComparison.Ordinal),
            settings.ActiveSipAccount.Id);

    private void OnRegistrationChanged(object? sender, SipRegistrationState state)
    {
        _log.LogInformation("Interno d'appoggio: registrazione {Status}", state.Status);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task StopAsync()
    {
        var engine = _engine;
        if (engine is null) return;

        _engine = null;
        Extension = null;
        engine.RegistrationStateChanged -= OnRegistrationChanged;
        Changed?.Invoke(this, EventArgs.Empty);

        try
        {
            await engine.StopAsync(CancellationToken.None).ConfigureAwait(false);
            await engine.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Arresto dell'interno d'appoggio non riuscito");
        }

        _log.LogInformation("Interno d'appoggio fermato");
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            await StopAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }
}
