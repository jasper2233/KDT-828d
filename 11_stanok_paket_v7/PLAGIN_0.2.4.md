# Plagin 0.2.4 — stanokdagi Claude uchun (2026-12-17 kechqurun, ofis «Papka mazmuni»)

> **DIQQAT (18.12): 0.2.4 O'RNATILMAYDI — o'rniga 0.2.5 (`PLAGIN_0.2.5.md`).** Bu fayldagi tavsif va tekshiruvlar 0.2.5 uchun ham to'g'ri.
> Farqi: omborga qoladigan qoldiq kesilgandan keyin ham firuza «OMBORGA». DLL va MD5 — `PLAGIN_0.2.5.md` dagi jadvaldan.

**0.2.2 va 0.2.3 o'rnatilmaydi. Ularning hamma tuzatishi shu versiyada bor.** Faqat BITTA fayl almashadi, KDT bir marta yopiladi.
0.2.3 dagi tuzatishlar `PLAGIN_0.2.3.md` da (ular o'zgarmadi, o'sha yo'riqnoma bo'yicha tekshir):
- ish fayli xaritadagi listdan;
- bog'lash diagnostikasi;
- keyingi polosa `OpBoardStruct` ichidan;
- o'q (nusxa polosa);
- ish jurnali `ChekLokal` da;
- bosim kartasi.

## 0.2.4 da yangi (egasi 17.12, rasm bilan kelishilgan)

### 1. Qoldiq ranglari — yo'l-yo'l YO'Q, to'liq bo'yoq, katta qora yozuv
| Nima | Xaritada |
|---|---|
| Ombordan olingan list (`mebelix_qoldiq_list="1"`) | Butun list **och jigarrang**, detallar orasidagi fon ham. List markazida katta qora **OMBORDAN**. Tekstura chizig'i ustidan ko'rinadi |
| Omborga qoladigan qoldiq (`mebelix_qoldiq="ombor"`) | **Firuza**, to'liq. Markazida katta qora **OMBORGA**, ostida `№<raqam>`. List teksturali bo'lsa tekstura chizig'i ham chiziladi |
| Mijozga ketadigan qoldiq (`mebelix_qoldiq="mijoz"`) | **KDT rangida**, MebeliX hech narsa chizmaydi (avvalgi ko'k yo'l-yo'l va «MIJOZGA» olib tashlandi) |
| Nostandart | Binafsha, o'zgarmadi |
| Kesilyapti / kesilgan | Sariq / yashil, o'zgarmadi |

Avvalgi jigarrang ramka va «OMBORDAGI QOLDIQ LIST» yozuvi olib tashlandi.

### 2. KDT o'lcham raqamlari bo'yoq ostida qolmaydi
- KDT detalni shu tartibda chizadi: to'ldirish → ramka → o'lcham raqamlari (`DrawRectSize`) → `GetTargetBoardShowCode` hodisasi.
- Plagin bo'yagandan keyin ramkani va o'lcham raqamlarini **KDT ning o'z `DrawRectSize` i bilan** qayta yozadi.
- `DrawRectSize` yopiq metod. KDT 3.0.2.2 da nomi chalkashtirilgan bo'lishi mumkin, shuning uchun u imzo bo'yicha topiladi: `float (Graphics, RectangleF, string, string, int, bool, bool)`.
- Jurnalda: `KDT o'lcham yozuvi: OpBoardDraw.<nom>`. Topilmasa: `topilmadi (N nomzod) — … plagin yozadi`. Bu holatda o'lchamni plagin o'zi yozadi. **Shu qatorni ofisga yubor.**

### 3. MebeliX rangi KDT sarig'i ustiga chizilmaydi
- Kesilayotgan detallar KDT ning ochiq metodidan olinadi: `OpBoardStruct.GetCurrentCutIdHashtableMultiple(indeks)`. Indeks — listning `GetCurrentMachiningBoardList()` dagi o'rni. KDT xaritaning o'zi ham shu bilan chizadi.
- Shu detallarga MebeliX rangi (binafsha, jigarrang, firuza) chizilmaydi, KDT sarig'i toza ko'rinadi.
- Jurnalda bir marta: `Kesilayotgan detallar: OpBoardStruct.GetCurrentCutIdHashtableMultiple(indeks)`.
- Metod topilmasa yoziladi: `… yo'q — MebeliX rangi KDT sarig'i ustiga ham chiziladi`.

### 4. Bosim kartasi joyi — KDT konteyner turidan qat'i nazar
- Egasi rasmida bo'sh joy tugmalar ostida, «Положение толкателя» panelidan yuqorida. 0.2.3 tugmalar `Table/FlowLayoutPanel` ichida bo'lsa yoki bo'sh joy tugmalar panelidan tashqarida bo'lsa kartani qo'ymasdi.
- 0.2.4 joyni avval tugmalar panelida, keyin uning 3 darajagacha ota panellarida qidiradi. `Table/FlowLayoutPanel` ga karta QO'SHILMAYDI.
- Joy tugmalar eni bo'yicha olinadi: eng pastki tugmadan 8 px pastdan boshlanib, pastdagi birinchi ko'rinadigan KDT boshqaruvigacha (masalan «Положение толкателя» paneli).
- Karta hech bir ko'rinadigan KDT boshqaruvi bilan ustma-ust tushmaydi: buni joy har soniya qayta hisoblanganda tekshiradi.
- Jurnalda:
  - `Bosim kartasi: KDT tugmasi btnScoringSaw WxH; konteynerlar: <panel> <tur> WxH <- <ota> … <- <forma>`;
  - `Bosim kartasi joyi: x,y WxH (konteyner <nom> <tur> WxH, tugmalar paneli | tugmalar panelidan N daraja yuqori)`;
  - joy topilmasa: `Bosim kartasi: KDT tugmalari ostida joy yo'q … | <panel>: <sabab> | …`.
- **«konteynerlar:» va «joyi:» (yoki «joy yo'q») qatorlarini TO'LIQ ofisga yubor, «Авто» sahifasini rasmga ol.**

## ENG MUHIM TEKSHIRUV (egasi 18.12): ranglar ish YUKLANISHI bilan, «Пуск» dan OLDIN
- Egasi 0.2.1 da ko'rgan: nostandart, OMBORGA va OMBORDAN ranglari faqat stanok kesishni boshlagandan keyin ochilgan.
- Sababi: 0.2.1 ish faylini faqat KDT ochilganda (`sawconfig.db`, eskirgan) va kesish boshlanganda (OnLargeBoardStarted) olardi.
- 0.2.3+ da fayl xaritadagi listning o'zidan olinadi (`CompleteBoard.folderName/fileName`), hech qanday KDT kesish hodisasini kutmaydi.
- Ofis stendi «hodisasiz» rejimida sinaldi — KDT dan BIRORTA ham kesish hodisasi kelmaydi, ish faqat import qilingan:
  - 1343 Sarvar: OMBORDAN, OMBORGA №7 va binafsha darhol chiqdi;
  - 1345 Farhod: panel1 da 3 binafsha, panel13 da OMBORGA №1 darhol chiqdi.
  - Rasmlar: `chek_namunalari\9_stend_importdan_keyin_sarvar.png`, `10_stend_importdan_keyin_farhod.png`.
- **Stanokda shuni BIRINCHI tekshir:** 0.2.4 o'rnatilib KDT ochilgach, operator ishni import qilsin, lekin «Пуск» ni BOSMASIN.
  - Xaritani rasmga ol: nostandart binafsha bo'lishi kerak; omborga qoladigan bo'lak firuza «OMBORGA №…»; ombordan olingan list jigarrang «OMBORDAN» (agar ishda bo'lsa).
  - Jurnalda `Ish fayli (xaritadagi listdan): …` va `Bog'lash diagnostikasi … topilmadi 0` bo'lishi kerak — «Пуск» siz.
  - Ranglar chiqmasa: jurnaldagi `Xarita paneli …`, `Ish fayli …`, `sawconfig.db …`, `Bog'lash diagnostikasi …` qatorlarini TO'LIQ ofisga yubor.
- Kesish boshlangach: ombordan olingan listning detallari kesish ranglariga o'tadi (kesilyapti — sariq, kesilgan — yashil). Omborga qoladigan bo'lak kesilguncha firuza turadi.

## Stend sinovlari (ofis)
- 1343 Sarvar test, kesish boshlanmagan:
  - panel1 butunlay och jigarrang, o'rtada «OMBORDAN»;
  - KDT o'lcham raqamlari, qizil ramka va «!» ko'rinadi;
  - nostandart 106×300 binafsha;
  - panel3 da 1830×1084 firuza «OMBORGA №7».
- Kesish davomida kesilgan detallar yashil, kesilayotgani sariq — jigarrang ularni yopmaydi.
- 1308 panel7: mijozga ketadigan bo'lak KDT rangida, yozuvsiz.
- Bosim kartasi:
  - tugmalar oddiy panelda — karta panel ichida;
  - tugmalar `FlowLayoutPanel` da, pastda «Положение толкателя» paneli bilan — karta bir daraja yuqoridagi panelda, ular orasida (454×68).
- Rasmlar: `chek_namunalari\6_stend_ombor_ranglari.png` (kesish davomida), `chek_namunalari\7_stend_karta_flowlayout.png` (FlowLayoutPanel varianti).
- V7 regressiyasi (birlashgan, boot, MES, UI) — hammasi ✓: ULANDI, MES cheklari QR=B-1_01_114_2 va B-1_01_115_1, jurnal zanjiri 15/15, sozlamalar bo'limlari joyida.

## Faqat BITTA fayl almashadi
| Fayl | Hajm | MD5 |
|---|---|---|
| `plugin\MebeliX\Mebelix.KdtQoshimcha.dll` (0.2.4) | 228352 | 42C0F8EF55A003CB9C0D80305434EB39 |

`0_MebelixBoot.dll`, `Mebelix.Yuklovchi.dll` (0.3, A0E564E9…) va `mebelix_kdt.ini` o'zgarmaydi.

## Qadamlar
O'rnatish `PLAGIN_0.2.3.md` dagi 1–4-qadamlar bilan bir xil. Faqat DLL 0.2.4 va zaxira papkasi `plagin_0.2.1`. Jurnalda bo'lishi kerak: `MebeliX qo'shimcha 0.2.4 yuklandi`.

Keyin:
0. **Import qilingan ish, «Пуск» siz** — yuqoridagi «ENG MUHIM TEKSHIRUV».
1. «Авто» sahifasini rasmga ol: karta tugmalar ostida bo'lishi va hech narsani yopmasligi kerak.
2. Jurnaldan `Bosim kartasi …` qatorlarini ofisga yubor.
3. Ombordan olingan listli ish bo'lsa, xaritani rasmga ol: OMBORDAN / OMBORGA, KDT raqamlari ko'rinishi kerak. Bunday ish yo'q bo'lsa, buni yoz.
4. Keyin `PLAGIN_0.2.3.md` 5–7-qadamlar: Farhod binafshalari, `Keyingi polosa … (GetMachiningCompBoard)`, o'q, chek.
