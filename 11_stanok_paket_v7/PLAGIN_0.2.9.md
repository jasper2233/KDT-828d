# Plagin 0.2.9 — stanokdagi Claude uchun (2026-12-21, ofis «Papka mazmuni»)

**0.2.9 = stanokdagi 0.2.8 («sariq», 20.12 kechqurun) + ikkita tuzatish.** 0.2.8 ning tavsifi o'zgarmagan holda shu
papkada: `PLAGIN_0.2.8.md`. 0.2.8 o'rniga 0.2.9 o'rnatiladi.

## Egasining qoidasi (20.12)
Detal KDT xaritasida YASHIL bo'lishidan oldin SARIQ bo'ladi (kesilyapti). **Chek shu sariq paytda chiqadi** — detal
stanokdan tushguncha tayyor turadi. Kesish sariqdan keyin to'xtab qolsa, MES da detal «kesildi» bo'lib qoladi va cheki chiqib
bo'lgan bo'ladi — qo'lda bekor qilinadi (egasi shu variantni qabul qilgan, o'lchovdan keyin qayta ko'riladi).

## 0.2.8 da nima bor (o'zgarmadi)
- Xaritada detal sariq bo'lganda ish jurnaliga bir marta `sariq` yozuvi (`fayl, detal_id, uzunlik, eni, label, buyurtma, sariq_soni`).
- Listda aynan BITTA detal sariq bo'lsa (`sariq_soni = 1`), arrachi MES ga kirgan va `MesYoqilgan=1` bo'lsa — skan va MES cheki
  shu paytda yuboriladi. Yashilda takror yuborilmaydi.
- Bir nechta detal birdan sariq bo'lsa yoki MES o'chiq bo'lsa — hammasi eskicha, yashilda.
- KDT sarig'i KDT ning o'z jadvalidan olinadi (`GetCurrentCutIdHashtableMultiple`). Ofisda tekshirildi: KDT xaritasi ham sariqni
  aynan shu jadval bilan chizadi (`MulSingleTurnBoardImage.panel1_Paint`, KDT DLL laridan faqat o'qib).

## 0.2.9 da tuzatildi
1. **Arrachi sariq va yashil orasida smenani yopsa** (yoki boshqa arrachi kirsa):
   - 0.2.8: yashilda stanokda IKKINCHI chek chiqardi (`ChekLokal=1`). Detal jurnalga `skan=false` bilan yozilardi, MES uni
     «MES siz ish» deb ham hisoblardi — ish haqi ikki marta.
   - 0.2.9: skan sariqda navbatga qo'yilgan bo'lsa, detal skanlangan hisoblanadi: ikkinchi chek yo'q, jurnalda `skan=true`.
2. **Kesish list oxiriga yetmay to'xtatilsa va boshqa ish yuklansa:**
   - 0.2.8: «sariqda yuborilganlar» ro'yxati faqat KDT detal id si bo'yicha edi va faqat list tugaganda tozalanardi. Yangi ishning
     SHU id li detali yashilda «sariqda yuborilgan» deb o'tkazib yuborilardi: MES ga skan ketmasdi, chek chiqmasdi.
     Jurnalda esa `skan=true` turardi.
   - 0.2.9: kalit = ish fayli nomi + detal id + label + buyurtma. Label raqamlari har buyurtmada 1 dan boshlanadi va XML da
     buyurtma bo'lmasligi mumkin, shuning uchun fayl nomi ham kalitda. Xuddi shu ish qayta kesilsa (to'xtatilgan list qaytadan),
     sariqda yuborilgan skan qayta yuborilmaydi — bitta detal, bitta skan.

## Ofis stendi (KDT ning o'z kutubxonalari, 1308 va 1345 ishlari; MES yopiq portda, so'rov tashqariga chiqmaydi)
| Ssenariy | 0.2.8 | 0.2.9 |
|---|---|---|
| A. Sariq → yashil | skan 1 (sariqda), takror yo'q ✓ | xuddi shunday ✓ |
| B. Sariq → arrachi chiqdi → yashil | **2-chek (PNG 1), `skan=false`** ✗ | chek 0, `skan=true` ✓ |
| C. Sariq → to'xtatildi → boshqa ish, shu id li detal yashil | **skan yo'q** (navbat 1) ✗ | skan bor (navbat 2) ✓ |
| D. MES o'chiq, `ChekLokal=1` | jurnal `sariq`, chek yashilda ✓ | xuddi shunday ✓ |
| E. Ikki detal birdan sariq | sariqda skan yo'q, yashilda 2 ✓ | xuddi shunday ✓ |

Stend: `_sinov\sariq_stend\SariqSinov.cs`. Plagin logida xato yo'q.

## Jurnalda (stanok)
- `Sariq: detal <id> (label <N>) — skan va chek sariq paytida yuborildi`
- `Detal <id> (label <N>): skan va chek sariq paytida yuborilgan` — shu detalning yashili
- `MebeliX qo'shimcha 0.2.9 yuklandi`

## Stanokda tekshirish (MES va chek yoqilgach)
1. Har `sariq` yozuviga (`sariq_soni = 1`, label > 0) mos `detal` yozuvi bormi (`detal_id` bo'yicha), `detal` da `skan=true`.
2. `sariq` → `detal` orasidagi soniyalar. Chek Godex dan detal tushishidan OLDIN chiqyaptimi.
3. `sariq_soni` taqsimoti: nechtasi 1, nechtasi 2. 2 lar ko'p bo'lsa — ofisga yubor.
4. MES da shu detal nusxasi bitta skan bilan «ARRA» dan o'tgan (ikki marta emas).

Hozir stanokda `MesYoqilgan=0`, `ChekLokal=0`: sariqda faqat jurnal yoziladi, chek chiqmaydi. MES serverga oldindan cheklar va
qoldiq qismi (dasturchilar, `MES_KDT_DASTURCHILARGA`) chiqmaguncha MES yoqilmaydi.

## Hali ochiq (egasiga savol)
MES o'chiq paytda chek stanokning o'zidan chiqadi (`ChekLokal=1`). Bu yo'lda chek hali ham YASHILDA chiqadi — sariqda chiqarish
faqat MES yo'lida qilingan. Egasi «chek detal tushguncha tayyor tursin» desa, stanok chekini ham sariqqa o'tkazish kerak.

## Faqat BITTA fayl almashadi
| Fayl | Hajm | MD5 |
|---|---|---|
| `plugin\MebeliX\Mebelix.KdtQoshimcha.dll` (0.2.9) | 241664 | 24DD9DA66F1B1F5AD98962D86D6F9828 |

`0_MebelixBoot.dll`, `Mebelix.Yuklovchi.dll` (0.3, A0E564E9…) va `mebelix_kdt.ini` o'zgarmaydi.
DLL ni almashtirish uchun KDT yopiq bo'lishi kerak (fayl band). **KDT ni egasining ruxsati bilan, stanok bo'sh paytda operator
yopadi.** Hozirgi 0.2.8 ni `D:\MebeliX_KDT\zaxira\sariq_028\` ga qo'y (0.2.7 nusxasi u yerda bor).

Stanokdagi 0.2.8 (241664 B, MD5 1B21E166…) ni ofisda bayt bo'yicha tekshirib bo'lmadi: patchdan ofisda yig'ilgan 0.2.8
240640 B chiqdi. Sabab kompilyator versiyasi bo'lishi mumkin. 0.2.9 ofisdagi manbadan yig'ilgan va stendda sinalgan.

**Qaytarish:** zaxiradagi 0.2.8 yoki 0.2.7 ni joyiga qo'y, yoki `mebelix_kdt.ini` da `Yoqilgan=0` (KDT yopiq paytda).
