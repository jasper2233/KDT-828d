# Plagin 0.2.3 — stanokdagi Claude uchun (2026-12-17, ofis «Papka mazmuni»)

> **DIQQAT: 0.2.3 O'RNATILMAYDI — O'RNIGA 0.2.4 (`PLAGIN_0.2.4.md`).** Quyidagi tavsif va tekshiruvlar 0.2.4 uchun ham to'g'ri;
> DLL va MD5 — `PLAGIN_0.2.4.md` dagi jadvaldan (paketda faqat 0.2.4 DLL bor).

0.2.2 hech qachon o'rnatilmagan. Uning hamma tuzatishi shu versiyada bor. Faqat BITTA fayl almashadi, KDT bir marta yopiladi.

## Nima tuzatildi (sening 17.12 topilmalaring bo'yicha)

### 1. Ish fayli — xaritadagi listning o'zidan (asosiy xato)
- Topilma: 0.2.1 ish faylini faqat KDT ishga tushganda (`sawconfig.db`, regex bilan birinchi moslik) va kesish boshlanganda
  (OnLargeBoardStarted) olgan. Import qilingan yangi ish (1345 Farhod) kesish boshlanguncha ESKI fayl (1308) bilan bo'yalgan,
  shuning uchun nostandart detallar binafsha bo'lmagan. 15:47 dagi «panel2 4:1» ham shundan.
- 0.2.3:
  - xarita har KDT listining faylini listning o'zidan oladi: `CompleteBoard.folderName/fileName`.
    Import bilan darhol, KESISHDAN OLDIN shu fayl bilan bo'yaladi. Jurnalda: `Ish fayli (xaritadagi listdan): <to'liq yo'l>  [oldingi: …]`;
  - `sawconfig.db` faqat zaxira. Hamma moslikdan mavjud va eng yangi fayl olinadi.
    Jurnalda: `sawconfig.db LastImportFileName: N ta moslik (…); zaxira ish fayli: …`;
  - fayl topilmasa oldingi ish fayli QAYTARILMAYDI (bo'sh);
  - kesishda (chek/label) ham fayl detal turgan KDT listidan olinadi.
- **Himoya:** ish fayli KDT listiga mos kelmasa (detallarning yarmidan kami topilsa) rang, tekstura va chek labeli BERILMAYDI.
  Jurnalda: `DIQQAT: ish fayli shu KDT listiga MOS EMAS (a/b detal topildi) — …`.

### 2. KDT detali → XML detal bog'lash (0.2.2 dan)
- id bo'yicha topilgan XML detal faqat uch shart bajarilsa qabul qilinadi:
  - ProcessInfo kodi mos (`printCode`=`print_code`, `p_code`=`code`);
  - o'lcham mos (`cut` × ota polosa `w`);
  - list paneli mos.
- Aks holda `print_code` + o'lcham bo'yicha qidiriladi. XML da o'lcham yo'q bo'lsa id rad etilmaydi.
- Diagnostika (bir marta, fayl × list):
  ```
  Bog'lash diagnostikasi: <TO'LIQ yo'l> [listdan|zaxira], KDT listi LxW noSameId=…, N detal -> XML panelK; id bo'yicha mos A, kod+o'lcham B, topilmadi C
    tb <id> <x>,<y> <en>x<bo'y> | PI pc=… kod=… PanelNo=… … | id-> … | => <part id>/panelN/pc…/L<label>[/nostd][/tex] (usul)
  ```

### 3. Keyingi polosa (avto bosim oldindan) — «aniqlanmadi» 4/4
- Sabab: stanokdagi xaritada `opb` = `OpBoardStruct`. Bu faqat o'ram: `NextMachiMiddleBoard` uning ichidagi himoyalangan
  (nomi chalkashtirilgan) `OpMidBoardCutEx` da.
- 0.2.3: ichki obyekt TURI bo'yicha topiladi. Polosaning listini KDT ning ochiq `GetMachiningCompBoard(MachiningMiddleBoard)` i beradi.
  KDT qoidasi: `midBoardIdWait` 0 bo'lsa keyingi polosa yo'q.
- Jurnalda:
  - bir marta `Keyingi polosa manbasi: PanelSaw.BoardCut.OpBoardStruct ichidagi PanelSaw.BoardCut.OpMidBoardCutEx.NextMachiMiddleBoard`;
  - har polosada `Keyingi polosa: panel P, indeks I, qatlam Q, en E, uzunlik U (GetMachiningCompBoard)` va
    `Keyingi polosa eni (oldindan): E`;
  - bo'lmasa sababi: `KDT NextMachiMiddleBoard = null (IsGetNextItemAheadOfTime=…)` yoki `KDT da keyingi polosa yo'q (midBoardIdWait 0 …)`.

### 4. Miltillovchi o'q — 13 kadrda yo'q edi
- Sabab: o'q KDT hodisasidagi polosa xaritadagi listda XUDDI SHU obyekt bo'lsa chizilardi.
  `MulSingleTurnBoardImage` listning NUSXASINI (SCopy) chizadi, shuning uchun obyekt boshqa.
- 0.2.3: polosa qiymat bo'yicha ham solishtiriladi (qatlam, o'lcham, x/y, id).
- Topilmasa bir marta yoziladi: `O'q: kesilayotgan polosa(lar) xaritadagi listda topilmadi — …`.

### 5. Ish jurnali
- 0.2.1 da jurnal faqat `MesYoqilgan=1` da yozilardi. Sendagi `MesYoqilgan=0, ChekLokal=0` da bo'sh bo'lishi — o'sha qoida edi.
- 0.2.3: egasining A qarori (chek doim MebeliX niki) bo'yicha `ChekLokal=1` bo'lsa ham yoziladi. Har chekning ID si jurnalda bo'ladi.

### 6. YANGI: bosim kartasi KDT «Авто» tugmalari ostida (egasi 17.12)
- Egasi: «bosim datchigi holati shu yerda edi» (avvalgi O'Z PANEL kartasi). Karta KDT tugmalari konteyneriga xotirada qo'shiladi.
  Faqat tugmalar OSTIDAGI bo'sh joyga qo'yiladi va KDT tugmalari ORTIDA turadi, ularni yopmaydi.
- Ko'rinishi: rangli doira va 3 qator:
  - `Давление 1 · Обычное  (АВТО)` / `Давление: функция выключена` / `Давление: реле не подключено`;
  - sabab;
  - `Текстура: есть/нет · <material> <qalinlik> мм`.
- Bosilsa: Avto / Давление 1 / Давление 2 / o'chirish menyusi (asboblar panelidagi bilan bir xil).
- Jurnalda:
  - `Bosim kartasi KDT tugmalari konteyneriga qo'shildi: <nom> <tur> WxH`;
  - `Bosim kartasi joyi: x,y WxH (konteyner …)`.
- Joy yetmasa karta chiqmaydi. Jurnalga `Bosim kartasi: KDT tugmalari ostida joy yo'q … tarkibi: <tugma[x,y WxH]> …` yoziladi.
  **Bu qatorni TO'LIQ ofisga yubor.**
- Sozlama: «Prijim bosimi» bo'limida «Bosim kartasi …» belgisi (ini `BosimKarta=1`). Bosim funksiyasi o'chiq bo'lsa karta yo'q.

## Stend sinovlari (ofis)
1. Ketma-ket ikki ish (sendagi holat): plagin 1308 bilan boshlaydi, xaritada KDT yopilmasdan import qilingan 1345 Farhod, kesish
   BOSHLANMAGAN:
   - panel1 da 3 ta binafsha (2200×1000, 100×1000 ×2), panel5 da 3 ta (2400×100 ×2, 800×100);
   - `Ish fayli (xaritadagi listdan): …1345 Farhod…  [oldingi: …1308…]`.
2. `opb` stendda ham `OpBoardStruct` kabi o'ram (ichki maydon nomi chalkash), hodisadagi polosalar NUSXA:
   - `Keyingi polosa … (GetMachiningCompBoard)`, en 998;
   - o'q ikkala panelda chiqdi.
3. 1308, `tb.id` +60 surilgan: 16/16 va 9/9 «kod+o'lcham», tekstura 5:0 / 0:9.
4. Bosim kartasi KDT tugmalari ostida, tugmalarni yopmaydi: «Давление: функция выключена», «Текстура: нет · LDSP KASHMIR SHAGREN 16 мм».
   Rasm: `chek_namunalari\5_stend_bosim_karta.png`.
5. V7 regressiyasi (birlashgan, boot, MES, UI) — hammasi ✓: ULANDI, MES cheklari QR=B-1_01_114_2 va B-1_01_115_1, jurnal zanjiri 15/15,
   sozlamalar bo'limlari joyida. v7_ui oynasida KDT tugmalari yo'q — `Bosim kartasi: KDT tugmalari … topilmadi — karta qo'yilmadi` (kutilgan).

## Faqat BITTA fayl almashadi
| Fayl | Hajm | MD5 |
|---|---|---|
| `plugin\MebeliX\Mebelix.KdtQoshimcha.dll` (0.2.3) | 221696 | 89A4C1EFFD83C96F6F00B31CA66E4473 |

`0_MebelixBoot.dll`, `Mebelix.Yuklovchi.dll` (0.3, A0E564E9…) va `mebelix_kdt.ini` o'zgarmaydi.
Yangi `BosimKarta` kaliti ini da bo'lmasa sukut 1 (yoqiq) bo'ladi.

## Qadamlar
1. MD5 ni tekshir (fleshka «Warning» berayotgan edi).
2. Stanok bo'sh bo'lsin. Egasidan KDT ni yopishga RUXSAT so'ra.
3. KDT yopilgach:
```powershell
$kdt = "D:\MachineryClientElectronicSaw"; $p = "<fleshka>\V7_UZGARISH"; $z = "D:\MebeliX_KDT\zaxira\plagin_0.2.1"
New-Item -ItemType Directory -Force $z | Out-Null
Copy-Item "$kdt\plugin\MebeliX\mebelix_kdt.ini" "$z\" -Force
Move-Item "$kdt\plugin\MebeliX\Mebelix.KdtQoshimcha.dll" "$z\" -Force
Copy-Item "$p\plugin\MebeliX\Mebelix.KdtQoshimcha.dll" "$kdt\plugin\MebeliX\" -Force
Get-ChildItem "$kdt\plugin" -Recurse -File | ForEach-Object { "{0} {1} {2}" -f $_.FullName, $_.Length, (Get-FileHash $_.FullName -Algorithm MD5).Hash }
```
4. Egasi ruxsati bilan KDT ni och. 20 soniyadan keyin jurnalda quyidagilar bo'lishi kerak:
   - `MebeliX qo'shimcha 0.2.3 yuklandi`;
   - `sawconfig.db LastImportFileName: …`;
   - `Bosim kartasi …`.
   «Авто» sahifasini rasmga ol: karta tugmalar ostida bo'lishi kerak.
5. Ekrandagi ish (1345 Farhod) bilan, kesishsiz:
   - `Ish fayli (xaritadagi listdan): D:\workstation\1345 Farhod 70 90\…xml`;
   - `Bog'lash diagnostikasi: … -> XML panelN; id bo'yicha mos …, topilmadi 0`;
   - nostandart detallar KESISHDAN OLDIN binafsha. Kutilgani: panel1 3, panel2 1, panel5 3, panel8 1, panel9 2, panel13 2.
     Ekrandagi listni sana.
6. Kesishda (operator):
   - polosa boshlanishida `Keyingi polosa: … (GetMachiningCompBoard)` va `Keyingi polosa eni (oldindan): …`;
   - KDT qizil uchburchagi yonida miltillovchi sariq o'q;
   - nostandart detal: binafsha → kesilayotganda sariq → kesilgach yashil.
7. Keyin 5-qadam (chek): avval PNG, keyin Godex. Faqat 0.2.3 bilan.

Agar diagnostikada `topilmadi C > 0`, `MOS EMAS` yoki `PI yo'q` chiqsa — chek sinovini to'xtat, blokni ofisga yubor.
