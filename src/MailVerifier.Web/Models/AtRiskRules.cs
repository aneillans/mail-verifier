using System.Text.RegularExpressions;

namespace MailVerifier.Web.Models;

/// <summary>
/// Address-only checks for spam-trap and role-mailbox risk. None of these needs an SMTP probe: a mailbox can
/// accept RCPT TO and still be a trap, so these signals stand alongside the probe result.
/// </summary>
public static partial class AtRiskRules
{
    /// <summary>Role mailboxes, matched against the whole local part only. Short names such as "hr", "info" or
    /// "mail" occur inside ordinary names and pinyin, so partial matching would flag real people.</summary>
    private static readonly HashSet<string> RoleMailboxNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "abuse", "accounts", "admin", "billing", "bounce", "bounces", "careers", "compliance", "contact",
        "customerservice", "devnull", "donotreply", "do-not-reply", "do_not_reply", "enquiries", "enquiry",
        "hello", "help", "hostmaster", "honeypot", "hr", "info", "inquiries", "inquiry", "jobs", "mail",
        "mailer-daemon", "mailerdaemon", "marketing", "nobody", "noreply", "no-reply", "no_reply", "null",
        "office", "postmaster", "press", "privacy", "root", "sales", "security", "service", "spam", "spamtrap",
        "support", "team", "test", "trap", "traps", "webmaster", "whois"
    };

    /// <summary>Trap and system names matched anywhere in the local part (separators removed). Each was checked
    /// against English words and pinyin syllables; none occurs inside an ordinary word or name.</summary>
    private static readonly string[] TrapTerms =
    [
        "abuse", "spam", "honeypot", "postmaster", "hostmaster", "webmaster", "mailerdaemon", "noreply",
        "donotreply", "devnull", "blackhole"
    ];

    /// <summary>Trap names too short or common to match inside other words (strap, trapeze, Trapp; nobodyelse).
    /// These match only as a whole token between separators or digits.</summary>
    private static readonly HashSet<string> TrapTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "trap", "traps", "nobody", "bounce", "bounces"
    };

    /// <summary>Ordinary words that contain "test". They are removed before looking for "test", so
    /// "latest_news" passes but "latest.test" is still caught.</summary>
    private static readonly string[] TestExceptions =
    [
        "testimon", "testament", "testif", "intestin",
        "contest", "protest", "attest", "detest",
        "favouritest", "favoritest",
        "latest", "greatest", "fastest", "hottest", "fattest", "fittest", "wettest", "flattest", "smartest",
        "shortest", "softest", "sweetest", "brightest", "tightest", "lightest", "slightest", "strictest",
        "quietest", "cutest", "whitest", "politest", "neatest", "rightest", "mightest"
    ];

    private static readonly string[] KeyboardRows = ["qwertyuiop", "asdfghjkl", "zxcvbnm"];

    /// <summary>Classic mashes shorter than the run length used below, and vertical patterns.</summary>
    private static readonly string[] KeyboardMashes = ["qwer", "asdf", "zxcv", "qazwsx", "qazxsw", "1qaz", "2wsx", "wsxedc"];

    /// <summary>Consecutive keys on one keyboard row (either direction) that count as a mash. Five, because
    /// four-letter runs such as "sdfg" or "hjkl" also occur as pinyin initials.</summary>
    private const int KeyboardRunLength = 5;

    private static readonly HashSet<string> BuiltInNeverSendDomains = new(NeverSendDomainList.BuiltIn, StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> NeverSendExceptions = new(NeverSendDomainList.Exceptions, StringComparer.OrdinalIgnoreCase);

    private static HashSet<string> _additionalRoleNames = new(StringComparer.OrdinalIgnoreCase);
    private static HashSet<string> _neverSendDomains = new(BuiltInNeverSendDomains, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyCollection<string> NeverSendDomains => _neverSendDomains;

    public static void Configure(IEnumerable<string>? additionalRoleNames, IEnumerable<string>? additionalNeverSendDomains)
    {
        _additionalRoleNames = new HashSet<string>(Clean(additionalRoleNames), StringComparer.OrdinalIgnoreCase);

        var domains = new HashSet<string>(BuiltInNeverSendDomains, StringComparer.OrdinalIgnoreCase);
        domains.UnionWith(Clean(additionalNeverSendDomains).Select(d => d.TrimStart('@').TrimEnd('.')));
        _neverSendDomains = domains;
    }

    public static bool IsRoleMailbox(string? email)
    {
        var (local, _) = Split(email);
        return local != null && (RoleMailboxNames.Contains(local) || _additionalRoleNames.Contains(local));
    }

    /// <summary>Returns why the address itself is risky, independent of any SMTP result. Empty if it isn't.</summary>
    public static IReadOnlyList<string> GetAddressReasons(string? email)
    {
        var (local, domain) = Split(email);
        if (local == null || domain == null)
            return [];

        var reasons = new List<string>();

        var neverSend = FindNeverSendDomain(domain);
        if (neverSend != null)
            reasons.Add($"Never-send domain ({neverSend})");

        var lower = local.ToLowerInvariant();
        if (RoleMailboxNames.Contains(lower) || _additionalRoleNames.Contains(lower))
        {
            reasons.Add($"Role mailbox ({lower})");
        }
        else
        {
            var trap = FindTrapName(lower);
            if (trap != null)
                reasons.Add($"Trap or role name ({trap})");
            else if (ContainsTest(lower))
                reasons.Add("Test address");
        }

        if (LooksLikeWebsite(lower))
            reasons.Add("Scraped address (website in name)");

        var mash = FindKeyboardMash(lower);
        if (mash != null)
            reasons.Add($"Keyboard mash ({mash})");

        return reasons;
    }

    internal static string? FindNeverSendDomain(string domain)
    {
        var d = domain.Trim().TrimEnd('.').ToLowerInvariant();
        while (true)
        {
            if (NeverSendExceptions.Contains(d))
                return null;
            if (_neverSendDomains.Contains(d))
                return d;

            var dot = d.IndexOf('.');
            if (dot < 0)
                return null;
            d = d[(dot + 1)..];
        }
    }

    internal static string? FindTrapName(string local)
    {
        var compact = Separators().Replace(local, "");
        foreach (var term in TrapTerms)
        {
            if (compact.Contains(term, StringComparison.Ordinal))
                return term;
        }

        return TokenSplit().Split(local).FirstOrDefault(TrapTokens.Contains);
    }

    internal static bool ContainsTest(string local)
    {
        var remaining = local;
        foreach (var exception in TestExceptions)
            remaining = remaining.Replace(exception, "|", StringComparison.Ordinal);

        return remaining.Contains("test", StringComparison.Ordinal);
    }

    /// <summary>The local part is a web address, such as "www.NAME.com@DOMAIN": a scraper took a URL for a
    /// mailbox name. ".cn" is left out because short pinyin parts ending ".cn" occur in real addresses.</summary>
    internal static bool LooksLikeWebsite(string local) => WebsiteLocalPart().IsMatch(local);

    internal static string? FindKeyboardMash(string local)
    {
        var compact = Separators().Replace(local, "");

        foreach (var mash in KeyboardMashes)
        {
            if (compact.Contains(mash, StringComparison.Ordinal))
                return mash;
        }

        foreach (var row in KeyboardRows)
        {
            foreach (var line in new[] { row, new string(row.Reverse().ToArray()) })
            {
                for (var i = 0; i + KeyboardRunLength <= line.Length; i++)
                {
                    var run = line.Substring(i, KeyboardRunLength);
                    if (compact.Contains(run, StringComparison.Ordinal))
                        return run;
                }
            }
        }

        var repeated = RepeatedLetters().Match(compact);
        return repeated.Success ? repeated.Value : null;
    }

    private static (string? Local, string? Domain) Split(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return (null, null);

        var at = email.LastIndexOf('@');
        if (at <= 0 || at == email.Length - 1)
            return (null, null);

        var local = email[..at].Trim();
        var domain = email[(at + 1)..].Trim();
        return (local.Length == 0 ? null : local, domain.Length == 0 ? null : domain);
    }

    private static IEnumerable<string> Clean(IEnumerable<string>? values) =>
        (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim());

    [GeneratedRegex(@"[.\-_+]")]
    private static partial Regex Separators();

    [GeneratedRegex(@"^www[.\-_]|\.(com|net|org|info|biz)(\.|$)")]
    private static partial Regex WebsiteLocalPart();

    [GeneratedRegex(@"[^a-z]+")]
    private static partial Regex TokenSplit();

    /// <summary>One letter four or more times in a row (xxxx). Digits are left out: runs such as 8888 are common
    /// in real CN freemail addresses.</summary>
    [GeneratedRegex(@"([a-z])\1{3,}")]
    private static partial Regex RepeatedLetters();
}
