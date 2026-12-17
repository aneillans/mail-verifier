using MailVerifier.Web.Models;

namespace MailVerifier.Web.Tests;

public class AtRiskRulesTests
{
    [Theory]
    [InlineData("someone@eyou.com", "Never-send domain (eyou.com)")]
    [InlineData("someone@YAHOO.COM.CN", "Never-send domain (yahoo.com.cn)")]
    [InlineData("someone@mail.china.com", "Never-send domain (china.com)")]
    [InlineData("someone@public.bta.net.cn", "Never-send domain (public.bta.net.cn)")]
    [InlineData("someone@tom.com", "Never-send domain (tom.com)")]
    [InlineData("13800138000@192.net", "Never-send domain (192.net)")]
    [InlineData("abuse@example.com", "Role mailbox (abuse)")]
    [InlineData("Hostmaster@example.com", "Role mailbox (hostmaster)")]
    [InlineData("mailer-daemon@example.com", "Role mailbox (mailer-daemon)")]
    [InlineData("abusexyz@example.com", "Trap or role name (abuse)")]
    [InlineData("report.abuse@example.com", "Trap or role name (abuse)")]
    [InlineData("no.reply@example.com", "Trap or role name (noreply)")]
    [InlineData("do-not-reply2@example.com", "Trap or role name (donotreply)")]
    [InlineData("my-spamtrap@example.com", "Trap or role name (spam)")]
    [InlineData("site_honeypot@example.com", "Trap or role name (honeypot)")]
    [InlineData("trap1@example.com", "Trap or role name (trap)")]
    [InlineData("nobody.here@example.com", "Trap or role name (nobody)")]
    [InlineData("test123@example.com", "Test address")]
    [InlineData("mytest@example.com", "Test address")]
    [InlineData("latest.test@example.com", "Test address")]
    [InlineData("qqasdfqq@example.com", "Keyboard mash (asdf)")]
    [InlineData("zxcvbnm_1@example.com", "Keyboard mash (zxcv)")]
    [InlineData("qazwsx88@example.com", "Keyboard mash (qazwsx)")]
    [InlineData("poiuyt@example.com", "Keyboard mash (poiuy)")]
    [InlineData("xxxx@example.com", "Keyboard mash (xxxx)")]
    [InlineData("www.sample.com@example.com", "Scraped address (website in name)")]
    [InlineData("www.1234567.com@example.com", "Scraped address (website in name)")]
    [InlineData("www.1234567@example.com", "Scraped address (website in name)")]
    [InlineData("WWW_shop@example.com", "Scraped address (website in name)")]
    [InlineData("shop.net.cn@example.com", "Scraped address (website in name)")]
    [InlineData("www.sample.info@example.com", "Scraped address (website in name)")]
    public void Flags_risky_addresses(string email, string expectedReason)
    {
        Assert.Contains(expectedReason, AtRiskRules.GetAddressReasons(email));
    }

    [Theory]
    [InlineData("john.smith@gmail.com")]
    [InlineData("abcdzzz@example.com")]          // pinyin initials
    [InlineData("samplename88888@example.com")]    // lucky-number digits
    [InlineData("latest.news@example.com")]
    [InlineData("contest-entries@example.com")]
    [InlineData("protester@example.com")]
    [InlineData("greatestfan@example.com")]
    [InlineData("testimony@example.com")]
    [InlineData("favouritestyle@example.com")]
    [InlineData("brightest.star@example.com")]
    [InlineData("strapline@example.com")]     // contains "trap"
    [InlineData("trapeze.artist@example.com")]
    [InlineData("nobodyknows@example.com")]
    [InlineData("information@example.com")]  // "info" is exact-match only
    [InlineData("hrabcd@example.com")]           // "hr" as pinyin initials
    [InlineData("mailman@example.com")]
    [InlineData("hjkl1234@example.com")]          // four-letter run, also pinyin initials
    [InlineData("someone@live.com")]
    [InlineData("someone@notyahoo.cn")]
    [InlineData("someone@vip.tom.com")]
    [InlineData("wwwabc@example.com")]            // pinyin, no www. prefix
    [InlineData("ab.cn@example.com")]             // .cn left out on purpose
    [InlineData("abcnet@example.com")]
    [InlineData("comet.fan@example.com")]
    [InlineData("john.comer@example.com")]      // paid TOM mail is still live
    public void Leaves_ordinary_addresses_alone(string email)
    {
        Assert.Empty(AtRiskRules.GetAddressReasons(email));
    }

    [Fact]
    public void Address_reason_makes_verified_result_at_risk()
    {
        var result = Verified("test@example.com");
        Assert.True(result.IsAtRisk);
        Assert.Contains("Role mailbox (test)", result.AtRiskReasons);
    }

    [Fact]
    public void Address_reason_does_not_mark_unverified_result_at_risk()
    {
        var result = Verified("test@example.com");
        result.MailboxExists = false;
        Assert.False(result.IsAtRisk);
        Assert.NotEmpty(result.AtRiskReasons);
    }

    [Fact]
    public void Clean_verified_result_is_not_at_risk()
    {
        var result = Verified("jane.doe@example.com");
        Assert.False(result.IsAtRisk);
        Assert.Empty(result.AtRiskReasons);
    }

    [Fact]
    public void Reasons_include_catch_all_and_soft_failure()
    {
        var result = Verified("jane.doe@eyou.com");
        result.IsCatchAll = true;
        result.IsPotentialSoftFailure = true;
        result.SoftFailureNote = "452 mailbox full";

        Assert.Equal(
            ["Soft-failure list match: 452 mailbox full", "Catch-all domain", "Never-send domain (eyou.com)"],
            result.AtRiskReasons);
    }

    private static VerificationResult Verified(string email) => new()
    {
        EmailAddress = email,
        DomainExists = true,
        HasMxRecords = true,
        MailboxExists = true
    };
}
