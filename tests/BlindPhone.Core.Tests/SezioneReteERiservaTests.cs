using BlindPhone.Core.Domain;
using BlindPhone.Core.Speech;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// La sezione «rete» del criterio di blocco e lo stato della registrazione sul server di
/// riserva.
/// </summary>
/// <remarks>
/// Decisioni D3 e D7 dell'analisi docs/ANALISI-ACCOUNT-SIP.md.
/// </remarks>
public sealed class SezioneReteERiservaTests
{
    [Fact]
    public void LaReteSiBloccaDaSola()
    {
        var criterio = new ConfigurationPolicy { LockedSections = [SettingsSection.Network] };

        Assert.False(criterio.CanEdit(SettingsSection.Network));
        Assert.True(criterio.CanEdit(SettingsSection.SipAccounts));
    }

    [Fact]
    public void UnCriterioCheBloccaGliAccountBloccaAncheLaRete()
    {
        // Un criterio scritto prima che la sezione esistesse blocca gli account, e la porta
        // SIP locale stava li': non deve trovarla aperta dopo l'aggiornamento.
        var criterio = new ConfigurationPolicy { LockedSections = [SettingsSection.SipAccounts] };

        Assert.False(criterio.CanEdit(SettingsSection.Network));
        Assert.True(criterio.CanEdit(SettingsSection.Audio));
    }

    [Fact]
    public void InSolaLetturaSenzaElencoNonSiModificaNiente()
    {
        var criterio = new ConfigurationPolicy { Access = PanelAccess.ReadOnly };

        Assert.False(criterio.CanEdit(SettingsSection.Network));
    }

    [Fact]
    public void LaReteHaUnNomePronunciabile()
    {
        Assert.Equal("rete", ConfigurationPolicy.DescribeSection(SettingsSection.Network));
    }

    [Fact]
    public void PassareAllaRiservaEUnCambioDaAnnunciare()
    {
        var principale = new SipRegistrationState(RegistrationStatus.Registered, "Comune");
        var riserva = principale with { OnBackupServer = true };

        Assert.False(principale.RepresentsSameStateAs(riserva));
        Assert.True(riserva.RepresentsSameStateAs(riserva with { ChangedAt = DateTimeOffset.Now }));
    }

    [Fact]
    public void LAnnuncioDiceCheSiESullaRiserva()
    {
        var testo = AnnouncementTexts.RegistrationChanged(
            new SipRegistrationState(RegistrationStatus.Registered, "Comune", OnBackupServer: true));

        Assert.Contains("server di riserva", testo, StringComparison.Ordinal);
        Assert.Equal(
            "Telefono registrato",
            AnnouncementTexts.RegistrationChanged(new SipRegistrationState(RegistrationStatus.Registered, "Comune")));
    }

    [Fact]
    public void IlDivietoDiceIlPrefissoCifraPerCifra()
    {
        var testo = AnnouncementTexts.DialingBlocked("899");

        Assert.Contains("non consentito", testo, StringComparison.Ordinal);
        Assert.DoesNotContain("899", testo, StringComparison.Ordinal);
    }
}
