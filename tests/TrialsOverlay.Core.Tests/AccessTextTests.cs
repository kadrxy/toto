using System.Text;

namespace TrialsOverlay.Core.Tests;

// Release 1.3.0 (spec B, C): access by allowlist, so the "not a member" state is gone and a not-member wire reason reads
// as no role; the no-role and consent texts are new.
public class AccessTextTests
{
    [Fact] public void AccessNoRole_Turkish() =>
        Assert.Equal("Bu Discord hesabının henüz izni yok. İzin için uygulamanın sahibine yaz.", WindowText.AccessNoRole);

    [Fact] public void AccessConsent_Turkish() =>
        Assert.Equal("Discord ID'min, oyun profil kimliğimin ve kaydettiğim kodların sunucuda saklanmasını, paylaştığım kodların oyun içi adım ve avatarımla gösterilmesini kabul ediyorum.",
            WindowText.AccessConsent);

    [Fact] public void NotMember_IsGoneEverywhere()
    {
        Assert.DoesNotContain("AccessNotMember", EnglishText.All.Keys);
        Assert.DoesNotContain("NotMember", Enum.GetNames<LoginDenial>());
        Assert.DoesNotContain("NotMember", Enum.GetNames<LoginStep>());
    }

    [Fact] public void NotMemberReason_ReadsAsNoRole()
    {
        var poll = OnlineJson.LoginPoll(200, Encoding.UTF8.GetBytes("{\"status\":\"denied\",\"reason\":\"not-member\"}"))!;
        Assert.Equal(LoginDenial.NoRole, poll.Denial);
        Assert.Equal(LoginStep.NoRole, OnlineFlow.Step(poll, TimeSpan.FromSeconds(1)));
    }
}
