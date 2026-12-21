# Stanokdagi Claude uchun vazifa — MebeliX V7 ni o'rnatish va sinash (2026-12-17)

Ofisdagi «Papka mazmuni» sessiyasidan. Egasi bu fleshkani (`V7_UZGARISH`) olib keldi. Egasi o'zbekcha (lotin) yozadi — javob ham shunday.

## 0. Avval o'qi
**ENG YANGI (21.12): `PLAGIN_0.2.9.md` — stanokdagi 0.2.8 («sariq»: chek detal sariq bo'lganda, `PLAGIN_0.2.8.md`) + ikki tuzatish: arrachi sariq va yashil orasida chiqsa ikkinchi chek chiqmaydi; to'xtatilgan kesishdan keyin boshqa ishning shu id li detali skansiz qolmaydi. 0.2.8 o'rniga 0.2.9 o'rnatiladi.**
**Oldingi (18.12): `PLAGIN_0.2.7.md` — omborga qoladigan astatka: list tugaganda «QOLDIQ» cheki (MES maketi, QR: ATX → MX kodi → MXKDT) va jurnalda `qoldiq` → MES omborida avtomatik «omborda». Keyin `PLAGIN_0.2.6.md` (butun list «ombordan» emas), `PLAGIN_0.2.5.md` (omborga astatka kesilgach ham firuza), `PLAGIN_0.2.4.md` (ENG MUHIM TEKSHIRUV — ranglar ish yuklanishi bilan), `PLAGIN_0.2.3.md`. 0.2.2–0.2.6 o'rnatilmaydi. Chek sinovi faqat 0.2.7 bilan.**
**Oldingi (17.12, 4-qadamdan keyin): `PLAGIN_0.2.1.md` — xarita (ranglar, o'q, avto bosim oldindan), podrezka, sozlamalar. Faqat plagin DLL almashadi.**

**YANGI (17.12, 3-qadamdan keyin): `YUKLOVCHI_0.3.md` — 0.2 da plagin ulanmadi (`PanelSaw.Base` nomli assembly yo'q).
Faqat `Mebelix.Yuklovchi.dll` almashadi. Shu fayldagi qadamlar bilan davom et.**

1. `CLAUDE.md` (shu papkada) — qadamlar, kutilgan natijalar, qaytarish. **Shu bo'yicha ishla.**
2. `URNATISH.md` — fayllar va MD5 jadvali.
3. `STANOKKA_OTISH_REJASI.md` — to'xtash rejasi.

## Qat'iy qoidalar (egasining talabi)
- **KDT ning hech narsasi o'zgartirilmaydi** — exe, dll, config, `Config\`, `sawconfig.db`, MySQL, chek shablonlari. Nomi ham
  o'zgartirilmaydi. Faqat `plugin\` ichiga BIZNING fayllar qo'yiladi va BIZNING eski fayllar zaxiraga olinadi.
- HASP / litsenziya / `锁机` ga tegilmaydi. KDT PLC porti COM2 ochilmaydi (rele — CH340, odatda COM18).
- Harakat tugmalari (Пуск, В ноль, Ручной) va «Открыть» — faqat operator bosadi.
- KDT ni yopish/ochishdan OLDIN egasidan ruxsat so'ra va stanok bo'shligini tekshir.
- KDT ning o'z chop etish sozlamasiga («Динамич.печать») TEGILMAYDI. Uni faqat egasi aytganda operator o'zgartiradi.
- Biror narsa kutilgandan farq qilsa — to'xta, `natija\HISOBOT_V7.md` ga yoz va ofisga xabar ber.

## Ish tartibi
1. Fleshkadagi `V7_UZGARISH` ni `D:\MebeliX_KDT\paket_v7\` ga ko'chir. MD5 larni `URNATISH.md` jadvali bilan solishtir
   (`Get-FileHash -Algorithm MD5`). Mos kelmasa — o'rnatma.
2. `CLAUDE.md` 0-qadam (faqat o'qish). Bugun ertalab kutilgan holat: `plugin\` da eski V4 fayllari
   (`0_MebelixBoot.dll` 4096 B, `Mebelix.KdtQoshimcha.dll` 109568 B, `mebelix_kdt.ini` 535 B) va KDT ning 3 ta `*Interface.dll` i.
3. Egasi ruxsat bergach: operator KDT ni yopadi → 1-qadam (eski fayllar zaxiraga) → 2-qadam (V7 nusxalash, MD5).
4. Egasi ruxsati bilan KDT ochiladi → 3-qadam (`MUVAFFAQIYAT` qatori).
5. 4-qadam: KDT panelidagi HAMMA MebeliX qo'shimchasi — jadvaldagi 11 band, ayniqsa **klapan (bosim)**: menyu, avto, sozlamalar.
6. 5-qadam: chek sinovi. Avval PNG fayl bilan (qog'ozsiz), keyin «Sinov cheki» bilan Godex dan bitta.
   Chek MES cheki maketida chiqishi kerak (namunalar: `chek_namunalari\`). Sinovdan keyin stanok chekini o'chirib qo'y.
7. Har qadam natijasini ofisga «Papka mazmuni» sessiyasiga SendMessage bilan qisqa yubor:
   - `yuklovchi_<sana>.log` dan 20 qator;
   - 4-qadam jadvali ✓/✗;
   - chek PNG fayllari ro'yxati.
   Muammo bo'lsa darhol yubor.

## MES (bugun YOQILMAYDI)
`MesYoqilgan=0` qoladi. MES server qismi kechqurun dasturchilar tomonidan qo'shiladi. Shundan keyin 2-bosqich: arrachi kirishi,
ishlar navbati, MES cheki (agent orqali). Stanokka MebeliX agenti o'rnatiladi — u kompyuter yonganda o'zi ishga tushadi.
Bu ham 2-bosqichda, alohida ko'rsatma bilan.

## Qaytarish (muammo bo'lsa, ≈5 daqiqa)
`CLAUDE.md` → «Qaytarish». Yoki tezroq: «MebeliX» → «Sozlamalar» … yoki `plugin\MebeliX\mebelix_kdt.ini` da `Yoqilgan=0`
(KDT yopiq paytda).
