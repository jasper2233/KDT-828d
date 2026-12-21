# Plagin 0.2.7 — stanokdagi Claude uchun (2026-12-18, ofis «Papka mazmuni»)

**0.2.2–0.2.6 O'RNATILMAYDI — o'rniga 0.2.7.** Avvalgi yo'riqnomalar tavsif va tekshiruvlar uchun qoladi:
`PLAGIN_0.2.6.md` → `PLAGIN_0.2.5.md` → `PLAGIN_0.2.4.md` (ENG MUHIM TEKSHIRUV) → `PLAGIN_0.2.3.md`.
Ulardagi DLL/MD5 o'rniga quyidagi jadval.

## Egasining qoidasi (18.12, tasdiqlangan)
- MX Kroy omborga deb belgilagan astatka (`mebelix_qoldiq="ombor"`) MES omborida «kutilmoqda» holatida turadi.
  MX Kroy uni kroydan keyin yuboradi, MES uni kutadi.
- Kerakli detallar kesib bo'lingach, list oxirida stanokda shu astatka uchun **«QOLDIQ» cheki** chiqadi (MES maketi).
- **Chek chiqishi bilan astatka MES omborida avtomatik «omborda»** bo'ladi, omborchi skanerini kutmaydi.
  Arrachi MES ga kirmagan bo'lsa ham shunday bo'ladi: jurnal MES ga keyin yetib boradi.
- Mijozning o'z astatkasi va materiali, butun list, mijozga ketadigan astatka — KDT rangida, chek chiqmaydi.

## 0.2.7 da yangi
1. **List tugaganda** (KDT `OnLargeBoardFinished`; bu stanokda har safar bitta jismoniy list — jurnalda «大板加工完成，数量: 1»)
   plagin shu listdagi har omborga qoladigan astatka uchun:
   - **«QOLDIQ» chekini** chiqaradi (MES `render_waste_label_png` maketi):
     - logo, «QOLDIQ», QR matni;
     - **O'lcham** (katta), Material;
     - buyurtma · loyiha · list, sana;
     - 28 mm QR.
     Namunalar: `chek_namunalari\15_qoldiq_cheki_atx.png`, `14_qoldiq_cheki_mxkdt.png`.
   - ish jurnaliga **`qoldiq`** yozuvini qo'shadi. MES uni olgach o'sha bo'lakni «omborda» qiladi (PR #41, `aae9465a`).
2. **Chekdagi QR** tartibi:
   1. MES ning shu bo'lak uchun ATX yorlig'i (`ATX-…`) — MES ochiq paytda `kdt-cheklar-oldindan` → `qoldiqlar` bilan
      `malumot\nusxa\<fayl>.qoldiq.txt` ga saqlanadi;
   2. bo'lmasa MES ombor shtrix-kodi (`MX-…`);
   3. MES bilan hech aloqa bo'lmagan — `MXKDT:<yozuv id>`.
3. Bo'lak listni shu listdagi detallar label raqamlari va o'lcham bo'yicha taniydi (±2 mm).
   Boshqa listdagi xuddi shu o'lchamli bo'lakka tegmaydi.
4. «MebeliX» → «Stanokdagi cheklar» oynasida qoldiq cheklari ham ko'rinadi. Qayta chiqarish o'sha «QOLDIQ» maketida.
5. Chek faqat stanok cheki yoqiq bo'lsa chiqadi (`ChekLokal=1`, egasining A yo'li). O'chiq bo'lsa faqat jurnal yoziladi.

## Jurnalda (stanok)
- `Qoldiq cheki (omborga): <fayl> panelN №R LxW -> <QR> (ATX | MX ombor | MXKDT)`
- `Chek № N (qoldiq cheki) chiqdi (<printer>, qoldiq cheki): <QR>`
- Muammoli holatlar:
  - `Qoldiq cheki: ish fayli shu listga mos emas …` — chek chiqmagan;
  - `Qoldiq cheki: <xato>`.
  Bularni ofisga yubor.

## Stanokda tekshirish
1. 0.2.7 o'rnatilgach, «omborga» astatkasi bor ish bo'lsa, xaritada firuza «OMBORGA №…» bo'lishi kerak.
   Bunday ish yo'q bo'lsa — egasidan so'ra: MX Kroy da qoldiq omborga belgilangan ish kerak.
2. Shu list kesib bo'lingach, Godex dan «QOLDIQ» cheki chiqishi kerak. Rasmga ol: o'lcham, material, QR.
   PNG sinovida (`ChekPrinter=png:…`) — PNG faylni ko'r.
3. MES ochiq bo'lsa, egasi MES → Ombor → Qoldiqlar da shu bo'lak «omborda» ekanini ko'rishi kerak.
   Bu faqat MES serveriga PR #41 qo'llangach ishlaydi (dasturchilar).

## Stend (ofis)
- QatlamSinov, «1343 Sarvar test», «list tugadi», panel3 «OMBOR №7» 1830×1084:
  - MES keshisiz → `MXKDT:…`;
  - MES keshida ATX bo'lsa → `ATX-B-2026-999-3`.
  - Ikkala chekning QR i OpenCV bilan o'qildi.
- V7 regressiyasi (birlashgan, boot, MES, UI) — hammasi ✓:
  - ULANDI, boot DLL yuklovchini yukladi;
  - MES cheklari QR=B-1_01_114_2 va B-1_01_115_1;
  - jurnal zanjiri 15/15;
  - sozlamalar oynasi joyida;
  - soxta MES `qoldiqlar` → keshda ATX qatori va MX kodi qatori.
- MES server qismi (PR #41, `aae9465a`):
  - oracle 73/73, jumladan 16-band (qoldiq) 6/6;
  - ruff, format va mypy toza;
  - patch `8e709ac0` ga qo'llanadi.

## Faqat BITTA fayl almashadi
| Fayl | Hajm | MD5 |
|---|---|---|
| `plugin\MebeliX\Mebelix.KdtQoshimcha.dll` (0.2.7) | 239616 | 0EE5B99468BE5351069C60D0947A6189 |

`0_MebelixBoot.dll`, `Mebelix.Yuklovchi.dll` (0.3, A0E564E9…) va `mebelix_kdt.ini` o'zgarmaydi.
Jurnalda: `MebeliX qo'shimcha 0.2.7 yuklandi`.
