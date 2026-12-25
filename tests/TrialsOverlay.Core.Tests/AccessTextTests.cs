namespace TrialsOverlay.Core.Tests;

// Release 1.3.0 (spec B, C): the "not a member" state went and the consent text is new. Open access (2026-12-22): any
// Discord account signs in, so the no-role state, its text and its "another account" button are gone too.
public class AccessTextTests
{
    [Fact] public void AccessConsent_Turkish() =>
        Assert.Equal("Discord ID'min, oyun profil kimliğimin ve kaydettiğim kodların sunucuda saklanmasını, paylaştığım kodların oyun içi adım ve avatarımla gösterilmesini kabul ediyorum.",
            WindowText.AccessConsent);

    [Fact] public void NotMember_IsGoneEverywhere()
    {
        Assert.DoesNotContain("AccessNotMember", EnglishText.All.Keys);
        Assert.DoesNotContain("NotMember", Enum.GetNames<LoginDenial>());
        Assert.DoesNotContain("NotMember", Enum.GetNames<LoginStep>());
    }

    [Fact] public void NoRole_IsGoneEverywhere()
    {
        Assert.DoesNotContain("AccessNoRole", EnglishText.All.Keys);
        Assert.DoesNotContain("AccessOtherAccount", EnglishText.All.Keys);
        Assert.DoesNotContain("NoRole", Enum.GetNames<LoginDenial>());
        Assert.DoesNotContain("NoRole", Enum.GetNames<LoginStep>());
        Assert.DoesNotContain("NoRole", Enum.GetNames<SessionStatus>());
        Assert.DoesNotContain("NoRole", Enum.GetNames<GateState>());
    }
}
