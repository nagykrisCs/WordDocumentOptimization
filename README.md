# Időkimutatás szétválasztása (Word Optimization)

## Mire jó?

Az SAP-ból mentett **időkimutatási listában** (RTF) minden dolgozó lapját **új oldalra** teszi.
Így a lista egyben kinyomtatható, vagy PDF-ként kiküldhető, és minden dolgozó csak a saját lapját kapja.

- Az **eredeti fájl nem változik**: az eredmény új fájlba kerül, az eredeti mellé.
- Telepíteni nem kell, rendszergazdai jog nem kell, internet nem kell. Csak a gépen lévő Microsoft Word.

## Letöltés

A kész program a GitHubon a **Releases** részben van: töltsd le a `WordOptimization-…-win-x64.exe` fájlt
(vagy a `.zip`-et, és csomagold ki). Telepíteni nem kell, rendszergazdai jog sem kell.

## Használat (3 lépés)

**1. Fájl kiválasztása** – húzd az SAP-ból mentett `.rtf` fájlt a program ablakába (vagy a program ikonjára),
vagy kattints a **Tallózás…** gombra. **Több fájlt is** kiválaszthatsz egyszerre: sorban egymás után
készülnek el. Ha valamelyik nem sikerül, a többi attól még elkészül.

![1. lépés – fájl kiválasztása](docs/kepernyokep-1.png)

**2. Mit készítsen?** – válaszd ki: **RTF**, **PDF** vagy **Mindkettő**. A program megjegyzi a választásod.

![2. lépés – formátum](docs/kepernyokep-2.png)

**3. Indítás** – kattints az **Indítás** gombra (vagy nyomj **Entert**). Az RTF pár másodperc alatt kész;
a PDF-hez a program a háttérben megnyitja a Wordöt, ez fél percig is eltarthat. Ha meggondolod magad: **Mégse** (vagy **Esc**) – ilyenkor nem jön létre új fájl.

![3. lépés – kész](docs/kepernyokep-3.png)

A végén ezt látod: *„✔ Kész: 143 dolgozó, mindegyik külön oldalon.”* Innen egy kattintással megnyithatod,
kinyomtathatod, vagy megnyithatod a mappáját.

Az új fájl neve az eredeti fájl nevéből készül, például `Oktober.rtf` → `Oktober_szeparalt.pdf`.
Ha már van ilyen fájl, a program nem írja felül, hanem `… (2)`, `… (3)` végű nevet ad.

**A vezetők külön fájlba kerülnek** (Merkert Gerhard, Lénárt Péter, F.Kiss Zoltán, Szűcs Máté,
Kosztelnik Árpád, Szilágyi Sándor): `Oktober_vezetok_szeparalt.pdf`, a kiválasztott formátumban.
A többiek fájljában ők már nem szerepelnek. A felismerés az SAP-azonosító alapján történik.
Ha változik a vezetők köre, szólj a kapcsolattartónak (a lista a programba van beépítve).

## Gyakori hibák

| Üzenet | Mit tegyél? |
|---|---|
| A fájl nyitva van a Wordben. | Zárd be a fájlt a Wordben, majd kattints az **Újra** gombra. |
| Ez nem úgy néz ki, mint az SAP időkimutatási lista. | Biztosan a jó fájlt választottad? Mentsd le újra az SAP-ból. |
| Ez nem RTF fájl. | Az SAP-ból mentett `.rtf` fájl kell (nem Word `.docx`, nem PDF). |
| A Microsoft Word nem található vagy nem indult el. | A programhoz telepített Word kell. Próbáld elindítani a Wordöt magát; ha az sem megy, szólj az IT-nak. |
| Az eredményt nem sikerült elmenteni. | Valószínűleg nincs írási jogod abba a mappába. Másold a fájlt az Asztalra, és próbáld onnan. |
| A fájl felépítése eltér a megszokottól. | A program biztonsági okból nem csinált semmit. Kattints a **Részletek az IT-nak** linkre, másold ki a szöveget, és küldd el az IT-nak. |

A **Részletek az IT-nak** szövegben nincsenek nevek és törzsszámok, nyugodtan elküldheted.

## Ha a Windows figyelmeztet

Az internetről vagy e-mailből letöltött programot a Windows néha nem engedi elindítani
(„A Windows megvédte a számítógépet”). Ilyenkor:

1. Jobb klikk a `WordOptimization.exe` fájlon → **Tulajdonságok**
2. Lent pipáld be: **Feloldás**
3. **OK**, majd indítsd el újra.

Ha a programot a **céges hálózati meghajtóról** töltöd le, ez a figyelmeztetés nem jelenik meg.

## Kapcsolat

Kérdés vagy hiba esetén: **Nagy Kristóf Csongor**, nak4mr@bosch.com
(Ugyanez látható a program ablakának alján is.)
