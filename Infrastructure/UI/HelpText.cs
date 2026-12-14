namespace WordOptimization.Infrastructure.UI;

/// <summary>Built-in help, shown when the online README cannot be opened.</summary>
public static class HelpText
{
    public static string Build(string supportContact) =>
        $"""
        Mire jó?
        Az SAP-ból mentett időkimutatási listában minden dolgozó lapját új oldalra teszi,
        így egyben kinyomtatható vagy PDF-ként kiküldhető. Az eredeti fájl nem változik.

        Használat
        1. Húzd az SAP-ból mentett .rtf fájlt az ablakba (vagy a program ikonjára),
           esetleg kattints a „Tallózás…” gombra. Több fájl is jöhet egyszerre:
           sorban egymás után készülnek el.
        2. Válaszd ki, mit szeretnél: RTF, PDF vagy mindkettő.
        3. Kattints az „Indítás” gombra (vagy nyomj Entert). Megszakítás: „Mégse” vagy Esc.

        Az eredmény az eredeti fájl mellé kerül, az eredeti nevével, például:
        Oktober.rtf → Oktober_szeparalt.pdf
        Ha már létezik ilyen fájl, a program nem írja felül, hanem „(2)”, „(3)” … végű nevet ad.

        A vezetők külön fájlba kerülnek, ugyanabban a formátumban:
        Oktober.rtf → Oktober_vezetok_szeparalt.pdf
        A többiek fájljában ők már nem szerepelnek.

        Gyakori hibák
        • „A fájl nyitva van a Wordben” – zárd be a Wordben, majd kattints az „Újra” gombra.
        • „Ez nem úgy néz ki, mint az SAP időkimutatási lista” – biztosan a jó fájlt választottad?
        • „A Microsoft Word nem található” – a programhoz telepített Word kell.

        Ha a Windows figyelmeztet
        Jobb klikk a programon → Tulajdonságok → „Feloldás” bejelölése → OK.
        Ha a céges hálózati meghajtóról töltöd le, ez a figyelmeztetés nem jelenik meg.

        Billentyűk: Enter = Indítás, Esc = Mégse, F1 = Súgó, Tab = következő gomb.

        {supportContact}
        """;
}
