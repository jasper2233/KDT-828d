# KDT plagin 0.2.8 — «sariq» hodisasi va chekni sariq paytida chiqarish

Sana: 2026-12-20, kechqurun. Bajarildi: MebeliX tomonidan, arra kompyuterida (CRD «kdt»).
Asos: 19-dekabr Telegram arxividagi `07_mebelix_kdt_plugin` manbasi (0.2.7).

Maqsad (egasining talabi): detal KDT xaritasida YASHIL bo'lishidan oldin SARIQ bo'ladi
(kesilyapti). Shu holatni ushlash va **chekni aynan o'sha paytda chiqarish** — chek detal
stanokdan tushguncha tayyor tursin.

---

## 1. KDT sarig'i aslida nima (KDT kodidan tekshirilgan)

Taxmin emas — `Mono.Cecil` bilan KDT ning o'z DLL laridan IL o'qildi (faqat o'qish):

```
PanelSaw.BoardCut.OpBoardStruct.GetCurrentCutIdHashtableMultiple(i)
  -> PanelSaw.BoardCut.OpMidBoardPanel.GetCurrentCutIdHashtableMultiple(i)
```

Ichida:
- har chaqiruvda YANGI `Hashtable` quriladi (`newobj`),
- `CurrentMachiningMiddleBoard.MachiningMidBoardList` bo'ylab tsikl — ayni paytda ishlov
  berilayotgan polosalar,
- har polosada `MachiningMiddleBoard::lowerCutId` — **arra tagidagi joriy kesim indeksi**,
- `MiddleBoard::lowerLevelCutList[lowerCutId].id` jadvalga `Add` qilinadi,
- chegara shartlari bilan `[lowerCutId + 1].id` ham qo'shilishi mumkin; shu jumladan
  `OpMidBoardBase.IsJustEqualCut` holati — u `PanelSaw.PanelCut.OpBoardInfoEx` da:
  `lowerLevelCutList.Count == 2` va `lowerLevelCutList[1].isJustEqual == true`,
- yordamchi shartlar: `WaitMiddleBoard.machPanel.IsNextPanel`, `midBoardIdWait`,
  `panelIdInSCopyWork`.

**Xulosa: sariq — polosa emas, aynan DETAL (bitta lower-level kesim).** Odatda jadvalda
1 ta id; 2 ta bo'lishi mumkin (juft «isJustEqual» kesim yoki joriy/keyingi o'tish payti).

Plagin tomoni: `Qatlam.Kesilyapti(b, tb)` = `h.ContainsKey(tb.id)`; kesh har qayta
chizishda tozalanadi (`PanelChizildi` -> `kesishIdlari.Clear()`), ya'ni eskirgan surat
ishlatilmaydi.

---

## 2. O'zgargan fayllar

Faqat ikkita fayl: `src/Qatlam.cs` va `src/Plagin.cs`. Boshqa hech narsa tegilmagan.
KDT fayllari, bazasi, HASP, COM2 — tegilmagan.

### 2.1 `src/Qatlam.cs`

Xarita chizilayotganda detal sariq bo'lsa plaginga xabar beriladi (ilgari shunchaki
`return` edi):

```diff
-                    if (Kesilyapti(b, tb)) return;                            // kesilyapti — KDT sarig'i
+                    if (Kesilyapti(b, tb)) { Sariqni(b, tb); return; }         // kesilyapti — KDT sarig'i
```

`Kesilyapti` yonida yangi yordamchi:

```csharp
/// <summary>Detal SARIQ bo'ldi (KDT uni hozir kesyapti) — plaginga bir marta xabar (Plagin.SariqDetal).
/// `h.Count` — shu listda ayni paytda sariq turgan detallar soni: 1 bo'lsa aynan shu detal kesilyapti.</summary>
void Sariqni(BoardInfo b, TargetBoard tb)
{
    if (tb.machined || q.plagin == null) return;
    try
    {
        Hashtable h; kesishIdlari.TryGetValue(b, out h);
        var ishX = ListIshi(b);
        q.plagin.SariqDetal(tb, Topish(tb, b, ishX), ishX, h != null ? h.Count : 0);
    }
    catch (Exception x) { XatoBirMarta("Sariq: " + (x.InnerException ?? x).Message); }
}
```

`sariq_soni` = `h.Count`, ya'ni KDT jadvalidagi id lar soni (bizning hisobimiz emas).

### 2.2 `src/Plagin.cs`

Versiya:

```diff
-[assembly: AssemblyVersion("0.2.7.0")]
-[assembly: AssemblyFileVersion("0.2.7.0")]
+[assembly: AssemblyVersion("0.2.8.0")]
+[assembly: AssemblyFileVersion("0.2.8.0")]
-        public const string Versiya = "0.2.7";
+        public const string Versiya = "0.2.8";
```

Ikkita yangi to'plam (list almashganda tozalanadi):

```diff
+        readonly HashSet<string> sariqlar = new HashSet<string>();        // shu listda `sariq` yozilgan detallar
+        readonly HashSet<string> sariqSkan = new HashSet<string>();        // skani SARIQ paytida yuborilganlar
```

```diff
-                lock (qulf) polosalar.Clear();
+                lock (qulf) { polosalar.Clear(); sariqlar.Clear(); sariqSkan.Clear(); }
```

Yangi metod (`OnFinishedProductCut` dan oldin):

```csharp
/// <summary>KDT xaritada detal SARIQ bo'ldi (kesilyapti) — ish jurnaliga bir marta `sariq` yozuvi (Qatlam chaqiradi, xarita
/// chizilganda). Yashil (OnFinishedProductCut) dan oldin keladi; `sariq_soni` = 1 bo'lsa aynan shu bitta detal kesilyapti.</summary>
public void SariqDetal(TargetBoard tb, XmlDetal xd, IshXml ish, int sariqSoni)
{
    if (tb == null || tb.isOffcuts || tb.machined || Hisob == null) return;
    if (xd != null && xd.Type != "1") return;                      // qoldiq/polosa — detal emas
    string kalit = !string.IsNullOrEmpty(tb.id) ? tb.id : tb.x + ":" + tb.y;
    lock (qulf) { if (!sariqlar.Add(kalit)) return; }
    string buyurtma = "";
    if (ish != null)
    {
        if (xd == null || !ish.Buyurtma.TryGetValue(xd.Panel, out buyurtma)) buyurtma = ish.BuyurtmaUmumiy;
        buyurtma = buyurtma ?? ish.BuyurtmaUmumiy;
    }
    Hisob.Yoz("sariq", new Dictionary<string, object>
    {
        { "fayl", Path.GetFileName(ish != null ? ish.Fayl ?? "" : "") },
        { "detal_id", tb.id }, { "uzunlik", tb.length }, { "eni", tb.width },
        { "label", xd != null ? xd.Label : 0 }, { "buyurtma", buyurtma ?? "" },
        { "sariq_soni", sariqSoni },
    });
    // Chek SARIQ paytida chiqsin (egasi 2026-12-20): aynan BITTA detal sariq bo'lganda skan (va MES cheki) shu yerda
    // yuboriladi — yashildan ~30 s oldin. Bir nechta detal birdan sariq bo'lsa, eskicha: yashilda (OnFinishedProductCut).
    if (sariqSoni == 1 && xd != null && xd.Label > 0 && Mes != null && Mes.Faol && Soz.MesYoqilgan)
    {
        string f = ish != null && !string.IsNullOrEmpty(ish.Fayl) ? ish.Fayl : IshFayli;
        lock (qulf) sariqSkan.Add(kalit);
        Mes.DetalKesildi(f, xd.Label, buyurtma);
        Jurnal.Yoz("Sariq: detal " + tb.id + " (label " + xd.Label + ") — skan va chek sariq paytida yuborildi");
    }
}
```

Yashilda takror yuborilmaydi:

```diff
                     bool skan = mesniki && label > 0 && Mes.Faol && Soz.MesYoqilgan;
-                    if (skan) Mes.DetalKesildi(IshFayli, label, buyurtma);
+                    string sKalit = !string.IsNullOrEmpty(tb.id) ? tb.id : tb.x + ":" + tb.y;
+                    bool sariqda; lock (qulf) sariqda = sariqSkan.Remove(sKalit);
+                    if (skan && sariqda) Jurnal.Yoz("Detal " + tb.id + " (label " + label + "): skan va chek sariq paytida yuborilgan");
+                    else if (skan) Mes.DetalKesildi(IshFayli, label, buyurtma);
                     else if (!mesniki) Jurnal.Yoz(...);
                     else if (!Mes.Faol && Soz.MesYoqilgan) Jurnal.Yoz(...);
```

---

## 3. Natijada oqim qanday bo'ldi

**SARIQ** (xarita chizilganda, `sariq_soni == 1`, arrachi MES ga kirgan):
1. ish jurnaliga `tur: "sariq"` yozuvi — `fayl, detal_id, uzunlik, eni, label, buyurtma, sariq_soni`;
2. `Mes.DetalKesildi(...)` -> navbat -> fon oqimi ->
   `POST /api/v1/bridge-agents/scan {qr_text, client_event_id, print_label: true}`.

Shu bitta so'rov MES da ikkala ishni qiladi: nusxa ARRA postidan o'tgan deb belgilanadi
(ish haqi ham) va chek navbatga tushadi (agent -> Godex).

**YASHIL** (`OnFinishedProductCut`): endi MES ga skan yuborilmaydi, faqat ish jurnaliga
`tur: "detal"` yozuvi (`skan: true`) va logda «skan va chek sariq paytida yuborilgan».

`sariq_soni != 1` bo'lsa — hammasi eskicha: chek va skan yashilda.

**MES tomonida kod o'zgarmadi.** `kdt_ish_yozuv.tur` erkin matn (varchar 20), noma'lum
tur if/elif zanjiridan o'tib jimgina saqlanadi — `sariq` yozuvlari shunchaki jurnalga tushadi.

---

## 4. Stanokda qilingan ishlar

| Ish | Tafsilot |
|---|---|
| Manba | Stanokdagi eski `D:\MebeliX_KDT\06_mebelix_plagin\manba` — 0.1.0.0, 11 fayl, yaroqsiz. Yangi manba (0.2.7 + patch) `D:\MebeliX_KDT\sariq_028\` ga qo'yildi (src 17 fayl, kdt_ref, asbob, yuklovchi, build.cmd) |
| Yig'ish | `cmd /c build.cmd` -> `YIG'ISH OK: bin\MebeliX\` (csc v4.0.30319, x86, HavolaQayta.exe bilan Culture=uz) |
| O'rnatish | `D:\MachineryClientElectronicSaw\plugin\MebeliX\Mebelix.KdtQoshimcha.dll` — 241 664 bayt, MD5 `1B21E166EA1F6E024F610F6DC0CC881A`, FileVersion 0.2.8.0 |
| Zaxira | `D:\MebeliX_KDT\zaxira\sariq_028\Mebelix.KdtQoshimcha_027.dll` (asl 0.2.7) va `..._028a.dll` (oraliq: sariq jurnali bor, chek yo'q) |
| KDT | Yopiq paytda o'rnatildi, keyin ochib sinaldi; ikkinchi versiyada KDT ni to'xtatib (bo'sh turgan, PLC uzilgan) almashtirildi va qayta ochildi |
| Jurnal | `22:27:58 MebeliX qo'shimcha 0.2.8 yuklandi`; rele COM18, «Ширина обработки» va «Total sawing length» maydonlari, bosim kartasi, MebeliX tugmasi, xarita paneli (`MulSingleTurnBoardImage`), arra chizuvchisi (`CutBoardDraw`) — hammasi topildi, `XATO`/`Exception` yo'q |
| Tasdiq | O'rnatilgan DLL ichida Cecil bilan: `System.Void Mebelix.KdtQoshimcha.Plagin::SariqDetal(PanelSaw.Base.TargetBoard, XmlDetal, IshXml, System.Int32)` |

Eslatma: DLL ni almashtirish uchun KDT ni yopish shart (fayl band bo'ladi). KDT o'z
oynasini `CloseMainWindow()` va `Alt+F4` bilan yopmaydi — bo'sh turganda `Stop-Process`
ishlatildi.

---

## 5. Hali tekshirilmagan / xavflar

1. **Jonli kesishda sinalmagan.** Ertalabki birinchi kesishdan keyin tekshiriladi:
   har `sariq` yozuviga mos `detal` yozuvi bormi (`detal_id` bo'yicha), `sariq` -> `detal`
   orasidagi soniyalar, `sariq_soni` taqsimoti (nechta 1, nechta 2).
2. **Yolg'on skan xavfi.** Sariqdan keyin kesish to'xtasa (avariya, operator bekor qilsa),
   MES da detal «kesildi» bo'lib qoladi va cheki chiqib bo'lgan bo'ladi — qo'lda bekor
   qilish kerak. Egasining qarori: hozircha shu variant (A) qoldirildi, o'lchovdan keyin
   qayta ko'riladi.
3. **Ajratilgan variant (B)** — sariqda faqat chek, yashilda skan — kerak bo'lsa:
   plaginda sariqda tanlangan QR ni eslab qolish + MES da `labels/reprint` ga yangi
   `sabab` qiymati yoki alohida «faqat chek» endpoint (hozirgi `sabab` faqat
   `chek_tugadi|chek_buzildi|xato_kesildi|boshqa` va u idempotent emas).
4. `sariq_soni == 2` ko'p chiqsa — qoidani «jadvaldagi birinchi id uchun chiqar» deb
   yumshatish mumkin.

**Orqaga qaytarish:** zaxira DLL ni joyiga qo'yish yoki `mebelix_kdt.ini` da `Yoqilgan=0`.

---

## 6. Qisqa xulosa

- Sariq holat detal darajasida ushlandi, KDT kodidan tasdiqlangan.
- Har sariq detal uchun ish jurnaliga `sariq` yozuvi ketadi (`sariq_soni` bilan).
- Aynan bitta detal sariq bo'lganda chek (va skan) shu paytda yuboriladi — yashildan oldin.
- MES serverida o'zgarish talab qilinmadi.
- Plagin versiyasi: **0.2.8**.
