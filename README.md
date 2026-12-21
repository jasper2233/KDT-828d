# KDT 828D — KDT KS828D arra stanogi uchun MebeliX qo'shimchasi

Bu repo — loyihaning hammasi: plagin manba kodi, stanokka o'rnatiladigan paket, MES va MX Kroy o'zgarishlari, sinov stendlari
va hujjatlar. Quyida to'liq tavsif: nima qilindi, qanday ishlaydi, holati, sinovlar, kamchiliklar va qolgan ishlar.
Repo tarkibi — 11-bo'limda.

Sana: 2026-12-21. Ishlar 15–21-dekabr kunlari bajarilgan. 0.2.8 Diyordan kelgan, stanokda 20.12 kechqurun o'rnatilgan.

KDT KS828D arra stanogining dasturiga (KDT_PreSize 3.0.2.2) MebeliX ning o'z imkoniyatlari qo'shildi: kesish xaritasidagi
ranglar, bosim relesi, arra hisobi, ish jurnali, cheklar va MES bilan bog'lanish. KDT ning birorta fayli o'zgartirilmagan.
Hammasi `plugin\` papkasiga qo'shilgan yangi fayllar orqali ishlaydi.

## 1. Hozirgi holat

| Qism | Holat |
|---|---|
| Plagin | Stanokda 0.2.8 (20.12 kechqurun, Diyordan): chek detal sariq bo'lganda. Ofisda 0.2.9 tayyor: 0.2.8 + ikki tuzatish (6-bo'lim), stanokka o'rnatilmagan. 0.2.7 dan keyin list kesilgani ma'lum emas. |
| Xarita ranglari | Stanokda ish yuklanishi bilan chiqishi tasdiqlangan. Kesish paytidagi ranglar 0.2.7 da faqat stendda tekshirilgan. |
| Bosim relesi | Rele va qo'lda almashtirish stanokda ishlaydi. Avtomatik rejim haqiqiy kesishda tekshirilmagan. Hozir o'chiq. |
| Arra metraji | Stanokda KDT hisoblagichi bilan mos: 400,53 m. |
| Cheklar | Tayyor, stendda sinalgan. MES yo'lida chek detal sariq bo'lganda chiqadi (0.2.8). Stanokda hali chiqarilmagan: Godex printeri USB da ko'rinmayapti. Hozir o'chiq. |
| MES bilan ishlash | Plaginda tayyor, stanokda yoqilmagan. |
| MES server qismi | Asosiy qismi dasturchilar tomonidan `dev` ga qo'shilgan. Qolgan ikki qism `dev` ga moslab tayyorlandi, qo'shilishi kerak (5-bo'lim). |
| MX Kroy | KDT fayliga kerakli belgilar qo'shilgan, `master` da. |

Stanok holati 18.12 soat 15:30 dagi ma'lumot va Diyorning 20.12 hisoboti (`Diyordan yangilash\KDT_PLAGIN_0.2.8_SARIQ.md`) bo'yicha yozilgan.

## 2. Nimalar qilindi

### Kesish xaritasi ranglari
Ranglar ish KDT ga yuklanishi bilan, «Пуск» bosilmasdan ko'rinadi.

| Nima | Kesishdan oldin | Kesilayotganda | Kesilgach |
|---|---|---|---|
| Oddiy detal | KDT rangi | sariq | yashil |
| Nostandart detal | binafsha | sariq | yashil |
| Ombordan olingan qoldiq list | to'liq och jigarrang, katta «OMBORDAN» | sariq | yashil |
| Omborga qoladigan qoldiq | to'liq firuza, katta «OMBORGA №…» | sariq | **firuza bo'lib qoladi** |
| Mijozga ketadigan qoldiq | KDT rangi | KDT rangi | KDT rangi |

- Omborga qoladigan bo'lak kesilgandan keyin ham firuza turadi, shunda operator uni adashib mijozga bermaydi.
- Butun odatiy list (2750×1830, 2800×2070, 2440×1220 …) va mijozning o'z materiali hech qachon «ombordan» deb bo'yalmaydi.
- KDT ning o'lcham raqamlari ranglar ustida ham o'qiladi.

Ombordan olingan qoldiq list (stend):

![Ombordan](11_stanok_paket_v7/chek_namunalari/13_stend_ombordan_qoldiq.png)

Omborga qoladigan bo'lak kesilgandan keyin (stend):

![Omborga](11_stanok_paket_v7/chek_namunalari/11_stend_omborga_kesilgandan_keyin.png)

### Tekstura
Teksturali listdan kesilgan har detalda list teksturasining yo'nalishi ingichka to'lqinli chiziq bilan ko'rsatiladi,
burib joylashtirilgan detalda ham. Teksturasiz listda chiziq yo'q.

### Bosim relesi
- USB rele (CH340, COM18) ikki qo'l regulyatori orasida klapanni almashtiradi: oddiy va past bosim.
- Rejimlar: avtomatik, qo'lda 1, qo'lda 2, o'chiq.
- Avtomatik rejim past bosimni HDF/fanera, 6 mm gacha yupqa material va 200 mm gacha tor detal uchun tanlaydi.
  Qoidalar sozlamalarda o'zgartiriladi.
- Keyingi polosa uchun bosim balka tushishidan oldin almashadi.
- Holat kartasi KDT ning «Авто» sahifasida, tugmalar ostida turadi va KDT tugmalarini yopmaydi.

### Arralar hisobi
Asosiy va podrezka arralarining kesgan metri alohida sanaladi. Chegaradan oshsa, plagin ogohlantiradi.

### Ish jurnali
Har list va detal stanokda 31 kun saqlanadi. Yozuvlar o'zaro zanjir qilib bog'langan, shuning uchun o'zgartirilgani bilinadi.
Jurnal MES yoki stanok cheki yoqilganda yoziladi.

### Cheklar
- Har kesilgan detalga MES cheki ko'rinishidagi chek chiqadi, MES ga kirilmagan bo'lsa ham.
- Omborga qoladigan bo'lakka list oxirida «QOLDIQ» cheki chiqadi. Chek chiqishi bilan bo'lak MES omborida avtomatik
  «omborda» bo'ladi, omborchi skaneri kerak emas.
- Chiqqan chekni stanokda qayta chiqarish mumkin.
- **Chek sariq paytida (egasi 20.12, 0.2.8).** Detal xaritada yashil bo'lishidan oldin sariq bo'ladi (kesilyapti). Listda aynan
  bitta detal sariq bo'lsa va arrachi MES ga kirgan bo'lsa, skan va MES cheki shu paytda yuboriladi, yashilda takrorlanmaydi.
  Chek detal stanokdan tushguncha tayyor turadi. Bir nechta detal birdan sariq bo'lsa yoki MES o'chiq bo'lsa, chek eskicha
  yashilda chiqadi. Har sariq detal ish jurnaliga `sariq` yozuvi bo'lib tushadi, MES uni shunchaki saqlaydi.
  Sariq KDT ning o'z jadvalidan olinadi. KDT xaritasi ham sariqni shu jadval bilan chizishi KDT kodidan tekshirildi.

![Qoldiq cheki](11_stanok_paket_v7/chek_namunalari/15_qoldiq_cheki_atx.png)

### MES bilan ishlash
- Arrachi KDT ichida login yoki beyjik bilan kiradi, yordamchilarni ro'yxatdan tanlaydi, smenani topshiradi.
- Ishlar navbati prioritet tartibida va mijoz nomi bilan ko'rinadi. Fayllar oldindan yuklanadi, internet uzilsa ham ish davom etadi.
- Plagin faylni KDT oynasida faqat tanlaydi, «Открыть» ni operator bosadi.
- MES siz qilingan ish keyin MES ga yuboriladi va o'sha paytda kirgan arrachining hisobiga yoziladi.

## 3. Plagin qanday ishlaydi

1. KDT ishga tushganda `plugin\0_MebelixBoot.dll` ni o'zi yuklaydi.
2. U `plugin\MebeliX\Mebelix.Yuklovchi.dll` ni ishga tushiradi. Yuklovchi KDT ning xotiradagi hodisa boshqaruvchisini topadi.
3. Yuklovchi `Mebelix.KdtQoshimcha.dll` ni ulaydi. Har hodisani avval KDT ning o'z obyekti, keyin MebeliX oladi.

O'chirish: `mebelix_kdt.ini` da `Yoqilgan=0`. To'liq olib tashlash: KDT yopiq paytda shu fayllarni `plugin\` dan olib qo'yish.

Plagin C# da yozilgan (.NET 4.7.2, 32-bit), taxminan 5 700 qator. Asosiy fayllar:

| Fayl | Vazifasi |
|---|---|
| `Plagin.cs` | KDT hodisalarini qabul qilish, qismlarni bog'lash |
| `Qatlam.cs` | Kesish xaritasidagi ranglar, tekstura, yozuvlar |
| `IshXml.cs` | Ish faylidagi MebeliX belgilarini o'qish |
| `Bosim.cs`, `Rele.cs`, `BosimKarta.cs` | Bosim qoidalari, rele, holat kartasi |
| `Arra.cs` | Arralar metraji |
| `Hisob.cs` | Ish jurnali |
| `Chek.cs`, `Qr.cs`, `ChekOyna.cs`, `Qayta.cs` | Cheklar, QR kod, qayta chiqarish |
| `MesKlient.cs`, `Smena.cs`, `IshNavbati.cs` | MES aloqasi, smena, ishlar navbati |
| `Oyna.cs`, `Sozlama.cs` | Menyu, sozlamalar oynasi, sozlamalar fayli |

## 4. MX Kroy da qilingan ishlar

Hammasi `master` ga qo'shilgan.

- `cc8033c` — KDT fayliga tekstura belgisi.
- `829d154` — plagin uchun belgilar: buyurtma, MES detal raqami, nostandart detal, «ombordan» va «omborga/mijozga».
- `9a0db94` — chuqur polosalarda oxirgi detal 2–3 mm kalta chiqishi tuzatildi. Sinov to'plamida kalta polosalar 253 tadan 0 ga
  tushdi, listlar 1186 tadan 1193 taga ko'paydi.

`0_MebelixBoot.dll` shu repoda, alohida `build/boot-dll` branchida yig'iladi (`e32978f`).

## 5. MES da qilingan ishlar

| PR | Mazmuni | Holat |
|---|---|---|
| #36 | Detallar ro'yxati va skan bilan chek | `dev` da |
| #37 | Arrachi va yordamchi smenasi | `dev` da |
| #38 | Chekni qayta chiqarish, arralar statistikasi | `dev` da |
| #39 | Arra almashtirishni tasdiqlash, brak, stanok chegaralari | `dev` da |
| #40 | Smenani topshirish, admin yopishi, logout to'sig'i | `dev` da |
| #41 | Ish jurnali, ishlar navbati, MES siz ish hisobi, cheklar, omborga qoldiq | qisman `dev` da, PR ochiq |

19.12 da `dev` tekshirildi. PR #41 dan `32b32eb8` holati qo'shilgan, dasturchilar unga moliya ekranlarini ham qilishgan.

**`dev` ga hali tushmagan ikki qism hozirgi `dev` ga (`be62c7bd`) moslab tayyorlandi:**
1. MES cheklarini stanokka oldindan yuklash va serverdan qayta chiqariladigan stanok chekining MES ko'rinishi.
2. Omborga qoldiq: chek chiqqanda bo'lakni avtomatik «omborda» qilish. Bu qism **stanokda MES va chek yoqilishidan oldin**
   serverga chiqishi kerak, aks holda oldin kelgan bo'laklar «kutilmoqda» holatida qoladi.

Patchlar `MES_server/dev_uchun` papkasida, qo'shish tartibi `DASTURCHILARGA.md` da. Dasturchilar hali qo'shmagan.

Moslash paytida 2-qismda xato topilib tuzatildi: bitta kartadan ikki list kesilganda arra skani va chek bitta bo'lakni ikki marta
sanab, hali kesilmagan bo'lakni ham «omborda» qilardi. PR #41 dagi eski patchda bu xato bor, shuning uchun u ishlatilmaydi.

`dev` dagi kod ishchi serverga chiqarilgan-chiqarilmagani tekshirilmagan.

## 6. Versiyalar tarixi

| Versiya | Sana | Nima o'zgardi | Stanokda |
|---|---|---|---|
| V1–V6 | 15–17.12 | KDT ga ulanish usullari. Hech biri ishlamadi: KDT qadoqlangan va o'z kutubxonalarini xotiradan yuklaydi. | V1–V5 sinalgan va olib tashlangan, V6 o'rnatilmagan |
| V7 | 17.12 | KDT fayllariga tegmasdan ulanish. Yuklovchi 0.3 haqiqiy KDT da ulandi. | o'rnatilgan |
| 0.2.1 | 17.12 | Xarita ranglari, o'q, podrezka, tekstura, sozlamalar | 18.12 gacha ishlagan |
| 0.2.2 | 17.12 | KDT detalini ish faylidagi detal bilan to'g'ri bog'lash | o'rnatilmagan |
| 0.2.3 | 17.12 | Yangi ish eski fayl ranglari bilan chiqishi tuzatildi, bosim kartasi | o'rnatilmagan |
| 0.2.4 | 17.12 | Qoldiqlar to'liq rangda, yo'l-yo'l chiziqlarsiz, katta yozuv bilan | o'rnatilmagan |
| 0.2.5 | 18.12 | Omborga qoladigan bo'lak kesilgach ham firuza | o'rnatilmagan |
| 0.2.6 | 18.12 | Butun list «ombordan» deb bo'yalmaydi | o'rnatilmagan |
| 0.2.7 | 18.12 | «QOLDIQ» cheki va MES omboriga avtomatik o'tish | 18–20.12 ishlagan |
| 0.2.8 | 20.12 | Chek detal sariq bo'lganda (Diyordan; stanokda yig'ilgan) | **hozir stanokda** |
| **0.2.9** | 21.12 | 0.2.8 + ikki tuzatish (pastda) | tayyor, o'rnatilmagan |

0.2.9 oldingi versiyalardagi hamma tuzatishni o'z ichiga oladi. Stanokka faqat `Mebelix.KdtQoshimcha.dll` almashadi:
`11_stanok_paket_v7\PLAGIN_0.2.9.md`.

0.2.8 da topilgan va 0.2.9 da tuzatilgan xatolar:
1. Arrachi sariq va yashil orasida smenani yopsa, stanokda ikkinchi chek chiqardi va detal «MES siz ish» deb ham yozilardi —
   ish haqi ikki marta.
2. Kesish list oxiriga yetmay to'xtatilib boshqa ish yuklansa, yangi ishning shu raqamli detali «sariqda yuborilgan» deb
   o'tkazib yuborilardi: MES ga skan ketmasdi, chek chiqmasdi, jurnalda esa «skan bor» turardi.

Stanokdagi 0.2.8 DLL ni ofisda bayt bo'yicha tekshirib bo'lmadi (ofisda yig'ilgani 1 KB kichik chiqdi). 0.2.9 ofisdagi manbadan
yig'ilgan va stendda sinalgan.

## 7. Sinovlar

**Stend (ofis):**
- KDT ning o'z yuklash kodi bilan ulanish, MES aloqasi (soxta server) va oynalar sinaldi.
- Jurnal zanjiri 15/15 to'g'ri, cheklardagi QR kodlar o'qildi.
- Ranglar kesishdan oldin, kesish paytida va kesilgandan keyin tekshirildi.

**Sariq stendi (21.12, `_sinov\sariq_stend`):** KDT ning o'z kutubxonalari bilan 5 ta holat, 0.2.8 va 0.2.9:
oddiy oqim, arrachi oraliqda chiqishi, to'xtatilgan kesishdan keyin boshqa ish, MES o'chiq, ikki detal birdan sariq.
0.2.8 da 2 ta holat xato, 0.2.9 da 5/5 to'g'ri. MES manzili yopiq portda edi, so'rov tashqariga chiqmagan.

**MES server qismi:** hozirgi `dev` ustiga qo'yib, haqiqiy Postgres bazasida sinaldi: 74/74. O'zgartirilmagan `dev` da shu sinov
59/61 (sanaga bog'liq xato), patch uni ham tuzatadi.

**Stanok (18.12, 0.2.7):**
- Plagin ulandi, KDT jurnalida xato yo'q.
- 1345-ishning 13-listida «OMBORGA №1» firuza va ikkita nostandart detal binafsha rangda kesishsiz chiqdi, KDT qayta ochilganda ham.
- Bosim kartasi to'g'ri joyda. Rejimlar qo'lda almashtirildi va rele buyruqlari jurnalga yozildi.
- KDT shu kuni ikki marta yopilgan (11:24 va 15:26). Ikkalasi ham oddiy yopilish, plaginga aloqasi topilmadi.

## 8. Ma'lum kamchiliklar

1. **Omborga qoldiq o'lchami 4–5 mm katta yoziladi.** Oxirgi bo'lak list chetigacha to'ldirilganda KDT «Недостаточно материала»
   deydi. Sabab: MX Kroy arra qalinligini 4,3 mm va bitta kesimga kam hisoblaydi, KDT esa 4,4 mm bilan. Misol: faylda 1616,1 mm,
   hisob bo'yicha haqiqiysi taxminan 1611,5 mm. Hisob bo'yicha boshqa detallarga ta'sir qilmaydi. Operator o'lchovi bilan
   tasdiqlash kerak.
2. **Bosim kartasi «Пуск» dan oldin materialni bilmaydi.** KDT materialni list boshlanganda beradi, ungacha avtomatik rejim oddiy
   bosimni ko'rsatadi. Keyingi versiyada materialni ish faylidan oldindan olish taklif qilingan.
3. **Jurnaldagi noto'g'ri yozuv.** Chek va MES ikkalasi o'chiq bo'lsa, plagin «faqat jurnal» deb yozadi, aslida ish jurnali ham
   yozilmaydi. Faqat matn xatosi.
4. **Godex printeri** stanok kompyuterida USB orqali umuman ko'rinmayapti. Kabel, USB uyasi yoki printerni tekshirish kerak.
5. **Sariqdan keyin kesish to'xtasa**, MES da detal «kesildi» bo'lib qoladi va cheki chiqib bo'lgan bo'ladi. Qo'lda bekor qilinadi.
   Egasi shu variantni qabul qilgan, o'lchovdan keyin qayta ko'riladi.
6. **Stanok cheki (MES siz) hali yashilda chiqadi.** Sariqda chiqarish faqat MES yo'lida qilingan. Egasining savoli kutilmoqda.
7. **Sariq jonli kesishda sinalmagan.** Hozir stanokda MES va chek o'chiq, shuning uchun sariqda faqat jurnal yoziladi.

## 9. Qolgan ishlar

1. Godex ni kompyuterga ko'rinadigan qilish.
2. Dasturchilar: tayyor patchlarni `dev` ga qo'shish (`DASTURCHILARGA.md`) va serverga chiqarish.
3. Stanok kompyuteriga MebeliX agentini o'rnatish.
4. Chek sinovi: avval rasm fayliga, keyin Godex ga. Cheklar to'g'ri chiqqach, operator KDT ning o'z chop etishini «Не печатать» qiladi.
5. 0.2.9 ni stanokka o'rnatish (fleshka bilan; KDT ni egasining ruxsati bilan, stanok bo'sh paytda operator yopadi).
   Keyin birinchi kesish: ranglar, o'q, keyingi polosa, avtomatik bosim, jurnalda `sariq` → `detal` juftliklari.
6. Shu kesishda operator o'lchovi: qoldiq va uning yonidagi bo'laklar.
7. O'lchovdan keyin qoldiq o'lchami bo'yicha qaror va tuzatish.
8. Keyingi versiya: bosim kartasi va jurnal matni; egasi aytsa, stanok chekini ham sariqqa o'tkazish.

## 10. O'zgarmas qoidalar

- KDT ning hech bir fayli, nomi, sozlamasi va bazasi o'zgartirilmaydi. Faqat `plugin\` ga yangi fayl qo'shiladi.
- KDT va MebeliX teng: KDT funksiyalari almashtirilmaydi va to'silmaydi.
- HASP va litsenziyaga tegilmaydi. KDT ning PLC porti COM2 hech qachon ochilmaydi.
- Harakat tugmalari va «Открыть» ni faqat operator bosadi.
- KDT ni yopish va ochish faqat egasining ruxsati bilan, stanok bo'sh paytda.

## 11. Repo tarkibi

| Papka yoki fayl | Nima |
|---|---|
| `07_mebelix_kdt_plugin` | Plagin (0.2.9), yuklovchi va boot manba kodi, KDT havola DLL lari (`kdt_ref`), yig'ish skripti `build.cmd`, yig'ilgan `bin` |
| `11_stanok_paket_v7` | Stanokka fleshka bilan olib boriladigan tayyor paket (0.2.9). Yo'riqnomalar: `URNATISH.md`, `PLAGIN_0.2.x.md`, stanokdagi Claude uchun `CLAUDE.md` va `VAZIFA_STANOK.md`. Chek namunalari |
| `MES_server` | `dev_uchun` — MES `dev` ga qo'shiladigan tayyor patchlar; PR #36–#40 patchlari; PR #41 papkasi (tarix uchun, undagi eski patch ishlatilmaydi) |
| `DASTURCHILARGA.md` | MES dasturchilari uchun: nima qo'shiladi va qanday |
| `MX_Kroy` | MX Kroy dagi o'zgarishlar (4 patch) va KDT fayl formati hujjati `kdt-xml.md` |
| `Diyordan yangilash` | Stanokda 20.12 kechqurun qilingan 0.2.8 («sariq») patchi va uning hisoboti |
| `_sinov` | Stendlar (KDT DLL nusxalari bilan), sinov natijalari, rasmlar, plaginning oldingi versiyalari (`*.bak_*`). Sariq stendi: `_sinov/sariq_stend` |
| `10_stanok_paket` | Eskirgan V3 paketi. **O'rnatilmaydi:** KDT sozlama faylini almashtiradi va KDT yopilib qolgan |
| `XULOSA.md`, `STANOKKA_OTISH_REJASI.md` | Kun bo'yicha batafsil xulosa va stanokka o'tish rejasi (yozilgan kunidagi holat) |
| `BAJARILGAN_ISHLAR.md` | Shu tavsifning zip uchun yozilgan nusxasi |
| `1000133_1308_Diyor_LDSP_Djekson_tyomniy.zip`, `5269235053659628962.jpg` | Sinovda ishlatilgan 1308-ish fayllari va stanokdan olingan rasm |

- **O'rnatish:** `11_stanok_paket_v7/URNATISH.md`, keyin `11_stanok_paket_v7/PLAGIN_0.2.9.md`. Fayllar MD5 jadvali shu yerda.
  Stanokka faqat fleshka bilan olib boriladi.
- **Yig'ish:** `07_mebelix_kdt_plugin/build.cmd` (Windows, .NET Framework 4.x `csc`, C# 5). KDT o'rnatilgan bo'lishi shart emas.
- **MES:** `DASTURCHILARGA.md`.
- Repoda KDT ning DLL nusxalari bor (`_sinov`, `07_mebelix_kdt_plugin/kdt_ref`). Ular KDT mulki, faqat sinov va kompilyatsiya uchun.
  Repo yopiq (private) saqlanadi.
- `XULOSA.md` va eski yo'riqnomalar yozilgan kunidagi holatni ko'rsatadi. Farq bo'lsa, shu hujjat to'g'ri.
- Stanokdagi Claude ning hisoboti (`HISOBOT_V7.md`) stanok kompyuterida, bu yerda yo'q.
- `KDT_MEBELIX_ISHLAR_2026-12-19.zip` va `MES_KDT_DASTURCHILARGA_2026-12-19.zip` repoga qo'yilmagan: ular shu papkalarning nusxasi.
