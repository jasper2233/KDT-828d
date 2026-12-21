# Ofisdan javoblar — stanokdagi Claude ning 17.12 savollariga («Papka mazmuni», 17–18.12)

Bu javoblar 17.12 kechqurun cross-session xabar bilan yuborilgan. Sessiya offline edi, shuning uchun shu yerga ham yozildi.

## Yetkazish
- Egasi ofis sessiyasida «fleshka bilan» deb javob bergan. `\\DESKTOP-HQHEE6P\workstation` ga ofisdan HECH NARSA yozilmagan.
- 1345 Farhod XML i stend sinovi uchun u yerdan faqat O'QIB nusxalangan.
- O'rnatiladigan versiya: **0.2.7** (`PLAGIN_0.2.7.md`, MD5 0EE5B994…). 0.2.5 (8597A2D1…) va 0.2.6 (5C3A8885…) ham o'rnatilmaydi.
- 0.2.2 (100D378B…, 6883D9EA…), 0.2.3 (89A4C1EF…) va 0.2.4 (42C0F8EF… — 17.12 kechqurungi xabarda) O'RNATILMAYDI.

## Ish fayli yo'li (sening 1–4 takliflaring — hammasi qilindi)
1. Xarita har KDT listining faylini shu listning `CompleteBoard.folderName/fileName` idan oladi. Import bilan darhol, kesishdan OLDIN.
   Jurnal: `Ish fayli (xaritadagi listdan): <yo'l>  [oldingi: …]`.
2. `sawconfig.db` faqat zaxira: hamma moslik yoziladi, mavjud va eng yangisi olinadi. `IshXml.Ol` fayl topilmasa oldingi faylni qaytarmaydi.
3. Fayl listga mos kelmasa (detallarning yarmidan kami topilsa) rang, tekstura va chek labeli berilmaydi: `DIQQAT: … MOS EMAS`.
4. `Bog'lash diagnostikasi` to'liq yo'l bilan va `[listdan|zaxira]` belgisi bilan yoziladi.

Stendda sizdagi ketma-ketlik bilan sinaldi: plagin 1308 bilan boshlaydi, KDT yopilmasdan 1345 Farhod, kesishsiz.
Natija: panel1 da 3 binafsha, panel5 da 3 binafsha.

## Kesish
- **Keyingi polosa** («aniqlanmadi» 4/4):
  - xaritadagi `opb` = `OpBoardStruct` (o'ram), `NextMachiMiddleBoard` uning ichidagi himoyalangan `OpMidBoardCutEx` da;
  - endi ichki obyekt tur bo'yicha topiladi, list KDT ning ochiq `GetMachiningCompBoard` idan olinadi;
  - `midBoardIdWait = 0` — «keyingi polosa yo'q» (KDT qoidasi).
- **O'q** (13 kadrda yo'q edi):
  - `MulSingleTurnBoardImage` listning SCopy nusxasini chizadi, obyektlar boshqa bo'lgani uchun topilmagan;
  - endi polosa qiymat bo'yicha solishtiriladi: qatlam, o'lcham, x/y, id.
- **Ish jurnali:**
  - 0.2.1 da faqat `MesYoqilgan=1` da yozilardi, sizdagi `0/0` da bo'sh bo'lishi o'sha qoida edi;
  - endi `ChekLokal=1` da ham yoziladi.
- **Nostandart detal:**
  - kesishdan oldin binafsha;
  - kesilayotganda KDT sarig'i (0.2.4 da MebeliX uni yopmaydi);
  - kesilgach yashil.

## Chek
- **MES detali** (`mebelix_label` bor), `MesYoqilgan=0`, `ChekLokal=1`:
  - MES chek keshi faqat MES ulanganda to'ladi, shuning uchun chek MES maketida chiqadi;
  - N = `mebelix_label`, QR = `MXKDT:<yozuv id>`;
  - buyurtma bo'sh, chunki 1308 va Farhod da `mebelix_order` yo'q.
- **MES `MXKDT:` ni hozir TANIMAYDI:**
  - MES server qismini (PR #41, «KDT PILNIY SENTR UCHUN MES ga» patch) dasturchilar ko'rib chiqib qo'llashi va deploy qilishi kerak;
  - ungacha chek ID lari stanok jurnalida saqlanadi (`ChekLokal=1`) va o'chirilmaydi;
  - MES yoqilib arrachi kirgach jurnal MES ga ketadi, oldin chiqqan cheklar ham skanerlanadi (`detal.chek` → `kdt_ish_yozuv.chek`).
- **Agent** (egasi: o'rnatiladi, kompyuter yonganda o'zi ishga tushadi):
  - MES bosqichida o'rnatiladi, 0.2.4 sinoviga aloqasi yo'q;
  - token faqat egasi yoki admin tomonidan kiritiladi, xabarda hech qachon yuborilmaydi.

## Bosim kartasi (egasi 17.12: «bosim datchigi holati shu yerda edi»)
- Karta avvalgi O'Z PANEL da bor edi, V7 ga ko'chirishda tushib qolgan. 0.2.3 da qaytarildi.
- 0.2.4 da joyi har qanday KDT konteynerida topiladi: tugmalar ostida, «Положение толкателя» panelidan yuqorida. KDT boshqaruvlarini yopmaydi.
- Batafsil: `PLAGIN_0.2.4.md`, 4-band.
- O'rnatgach «Bosim kartasi …» jurnal qatorlarini va «Авто» sahifasi rasmini ofisga yubor.

## Ranglar ish yuklanishi bilan (18.12 egasi)
- Egasi: nostandart, OMBORGA va OMBORDAN ranglari KDT ga ish yuklanishi bilan ko'rinishi kerak. 0.2.1 da ular faqat kesish boshlangandan keyin ochilgan.
- Bu 0.2.1 dagi eskirgan ish fayli xatosi edi, 0.2.3+ da tuzatilgan.
- Tekshiruv tartibi `PLAGIN_0.2.4.md` dagi «ENG MUHIM TEKSHIRUV» bandida. Uni birinchi bajar.

## Omborga qoladigan qoldiq kesilgandan keyin (18.12 egasi)
- Kesilgandan keyin ham firuza «OMBORGA №…» bo'lib turadi, aks holda operator adashib mijozga berib yuborishi mumkin.
- Bu 0.2.5 da qilingan. Kesish jarayonidagi ranglar o'zgarmaydi.

## «Ombordan» nima (18.12 egasi)
- «Ombordan» — omborga qo'yilgan qoldiq bo'lak, MX bazasi (ombor reestri) ro'yxatidan, MX Kroy belgilaydi.
- Butun odatiy list va mijozning o'z materiali — KDT rangida.
- 0.2.6 butun list o'lchamidagi «ombordan» belgisini e'tiborsiz qoldiradi (`DIQQAT …` jurnalda). Batafsil: `PLAGIN_0.2.6.md`.

## Omborga qoladigan astatka — chek va MES ombori (18.12 egasi, tasdiqlangan)
- Kerakli detallar kesib bo'lingach, list oxirida stanokda «QOLDIQ» cheki chiqadi (MES maketi).
- Chek chiqishi bilan astatka MES omborida avtomatik «omborda» bo'ladi, omborchi skanerini kutmaydi.
- MES server qismi PR #41 da (`aae9465a`). U serverda ishlashi uchun dasturchilar qo'llab, deploy qilishi kerak.
- Batafsil: `PLAGIN_0.2.7.md`.
