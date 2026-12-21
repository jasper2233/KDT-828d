# Plagin 0.2.5 — stanokdagi Claude uchun (2026-12-18, ofis «Papka mazmuni»)

> **DIQQAT: 0.2.5 O'RNATILMAYDI — o'rniga 0.2.6 (`PLAGIN_0.2.6.md`).** Bu fayldagi qoida 0.2.6 da ham bor. DLL/MD5 — `PLAGIN_0.2.6.md` dan.

**0.2.2, 0.2.3 va 0.2.4 O'RNATILMAYDI — o'rniga 0.2.5.** 0.2.4 dan farqi bitta qoida (egasi 18.12). Qolgan hammasi
`PLAGIN_0.2.4.md` (va u ko'rsatgan `PLAGIN_0.2.3.md`) bo'yicha. Ulardagi DLL/MD5 o'rniga quyidagi jadval.

## Yangi qoida
- **Omborga qoladigan qoldiq kesilgandan KEYIN HAM firuza va katta qora «OMBORGA №…» bo'lib turadi.**
  Egasi: «bo'lmasa operatorlar adashib mijozga berib yuborishi mumkin».
- Kesilayotgan paytda — KDT sarig'i (kesish jarayonidagi ranglar o'zgarmaydi).
- Boshqa hamma detal (ombordan olingan listdagilar ham) kesilgach KDT/MebeliX kesish rangida: sariq → yashil.
- Ranglar ish KDT ga **yuklanishi bilan**, «Пуск» dan oldin chiqadi. Tekshiruv `PLAGIN_0.2.4.md` dagi «ENG MUHIM TEKSHIRUV» bandida.

## Stend
- 1343 Sarvar, hamma detal va qoldiq kesilgan holatda: «OMBORGA №7» firuza qoldi, qolganlari yashil.
  Rasm: `chek_namunalari\11_stend_omborga_kesilgandan_keyin.png`.
- Kesish hodisasisiz (faqat import): rasmlar 9 va 10, natija 0.2.4 dagi bilan bir xil.
- V7 regressiyasi (birlashgan, boot, MES, UI) — hammasi ✓: ULANDI, `0.2.5 yuklandi`, MES cheklari QR=B-1_01_114_2 va B-1_01_115_1,
  jurnal zanjiri 15/15, sozlamalar bo'limlari joyida.

## Faqat BITTA fayl almashadi
| Fayl | Hajm | MD5 |
|---|---|---|
| `plugin\MebeliX\Mebelix.KdtQoshimcha.dll` (0.2.5) | 228352 | 8597A2D1F6754F1ED72A803CB4EE96D8 |

`0_MebelixBoot.dll`, `Mebelix.Yuklovchi.dll` (0.3, A0E564E9…) va `mebelix_kdt.ini` o'zgarmaydi.
Jurnalda: `MebeliX qo'shimcha 0.2.5 yuklandi`.
