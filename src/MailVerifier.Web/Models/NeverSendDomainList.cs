namespace MailVerifier.Web.Models;

/// <summary>
/// Consumer mail domains whose free service has shut down. Old mailboxes on them get recycled into spam traps,
/// and many still have a live MX (new owner, parked domain or trap operator), so an SMTP probe can't be trusted.
/// Subdomains match too. Reviewed 17 Dec 2026 against provider notices, the Wikipedia "Telco consumer email"
/// table and SMTPedia's old-domain list, with a DNS check of each domain.
/// Deliberately left out: domains that still work as a paid service (Virgin Media, TalkTalk, Plusnet, TPG,
/// TDS, NOS, lycos.com, online.no), domains still used for staff mail (tdc.dk, telenor.se, play.pl),
/// 192.com (a UK people-search company, unrelated to the China Broadnet mailbox), shutdowns not yet in effect (cablenet.com.cy, mimer.no, plala.or.jp, hslnet.nl, vtext.com) and migrations
/// to another mail host (att.net, comcast.net, cox.net, verizon.net).
/// </summary>
internal static class NeverSendDomainList
{
    public static readonly string[] BuiltIn =
    [
        // China: from the 17 Dec 2026 BigList spam-trap cleanup.
        "eyou.com", "live.cn", "citiz.net", "msn.cn", "gznu.edu.cn", "china.com", "chinaren.com", "etang.com",
        "371.net", "sogou.com", "hotmail.com.cn", "btamail.net.cn", "public.bta.net.cn", "public1.sz.js.cn",
        // China: Yahoo China (Aug 2013), TOM free mail (Sep 2024; paid VIP excepted below), China Broadnet
        // 192 mailbox (phone number @192.net, built on Alibaba Cloud Mail; closed 1 Dec 2023, MX still live).
        "yahoo.com.cn", "yahoo.cn", "tom.com", "192.net",

        // Closed free webmail.
        "myway.com", "mailcity.com", "operamail.com", "indiatimes.com", "excite.com", "excite.co.uk",
        "excite.co.jp", "love.com", "ctemplar.com", "skiff.com", "onmail.com", "myblackberry.com", "epost.de",
        "goo.jp", "dreamwiz.com", "e-mail.ua", "liveinternet.ru", "hispavista.com", "luukku.fi", "ptt.rs",
        "nexus.hu", "online.de", "voila.fr", "passagen.se", "frisurf.no", "netcom.no", "yaani.com",
        "txt.att.net", "worldnet.att.net",
        // Lycos Europe (Feb 2009).
        "lycos.co.uk", "lycos.de", "lycos.fr", "lycos.it", "lycos.es", "lycos.nl", "lycos.se", "lycos.at",
        "lycos.ch",

        // UK: Orange / EE (May 2017), Tesco (Jun 2018).
        "orange.net", "orangehome.co.uk", "wanadoo.co.uk", "freeserve.co.uk", "tesco.net",
        // Ireland, Italy, Greece, Malta.
        "vodafone.ie", "vodafone.it", "teletu.it", "otenet.gr", "hol.gr", "maltanet.net", "go.net.mt",
        // Spain: Terra (2013), ONO (2019), MasOrange (Sep 2025).
        "terra.es", "ono.com", "orange.es", "wanadoo.es", "ya.com", "amena.com", "ctv.es", "jet.es",
        "wanadoadsl.net", "mixmail.com", "jazzfree.com", "autocity.com", "eresmas.com", "eresmas.net",
        "telepolis.com", "orangemail.es",
        // Nordics.
        "bredband.net", "bredbandsbolaget.se", "comhem.se", "tele2.se", "tele2.no", "c2i.net",
        // Germany, Central and Eastern Europe.
        "telta.de", "upcpoczta.pl", "chello.pl", "upcmail.cz", "chello.cz", "karneval.cz", "mistral.cz",
        "upcmail.hu", "chello.hu", "monornet.hu", "upctelekom.hu", "digikabel.hu", "invitel.hu", "fibermail.hu",
        "vnet.hu", "hdsnet.hu", "globonet.hu", "euroweb.hu", "eol.hu", "dunaweb.hu", "anet.hu", "profinter.hu",
        "kulturnet.hu", "stonline.sk", "t-zones.sk", "posta.telekom.sk", "mail.t-com.sk", "orangemail.sk",
        "vip.hr", "vip.rs",

        // USA and Canada ISPs.
        "alltel.net", "clearwire.net", "cableone.net", "newwavecom.net", "nwcable.net", "mycitycable.com",
        "nova1net.com", "cfu.net", "hargray.com", "mydurango.net", "unitel.me", "bluestreakme.com",
        "hughes.net", "usinternet.com", "usiwireless.com", "pixi.net", "pixi.com", "hula.net", "alohausi.com",
        "usihi.com", "luaumail.com", "bcremc.net", "eoni.com", "quadro.net", "ptera.net", "evertek.net",
        "netllc.net", "gtel.net", "valstar.net", "b2b2c.ca", "ezlink.on.ca", "ezlink.ca",
        // Metronet legacy ISP domains (Jun 2026).
        "mymetronet.net", "cinergymetro.net", "deskmedia.com", "cannon.net", "dmbroadband.com", "gofast.am",
        "smig.net", "mhtele.com", "firstmileusa.com", "gotown.net", "firesmile.net",

        // Latin America and Caribbean: Movistar (Jul 2021), Telecom / Fibertel (Oct 2026).
        "speedy.com.ar", "infovia.com.ar", "satlink.com", "cpsarg.com", "advancedsl.com.ar", "overnet.com.ar",
        "fibertel.com.ar", "lanet.com.ar", "jetband.com.ar", "flash.com.ar", "citynet.net.ar",
        "caribserve.net", "batelnet.bs",

        // Asia-Pacific and Africa.
        "vodafone.co.nz", "vodafone.net.nz", "clear.net.nz", "es.co.nz", "ihug.co.nz", "paradise.net.nz",
        "pcconnect.co.nz", "quik.co.nz", "wave.co.nz", "southernphone.net.au", "mopera.net", "mopera.ne.jp",
        "streamyx.com", "tm.net.my", "hsbb.com.my", "bluehyppo.com", "truemail.co.th", "trueinternet.co.th",
        "mtcmobile.com.na"
    ];

    /// <summary>Subdomains of a listed domain that are still live, such as TOM's paid VIP mail.</summary>
    public static readonly string[] Exceptions = ["vip.tom.com"];
}
