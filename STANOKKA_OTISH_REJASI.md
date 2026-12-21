# KDT stanogiga o'tish rejasi (KS828D, kompyuter DESKTOP-HQHEE6P)

Sana: 2026-12-17. Qadamlar batafsil: `11_stanok_paket_v7\CLAUDE.md` (stanokdagi Claude shu bo'yicha ishlaydi), qisqasi: `URNATISH.md`.

**Qoidalar (o'zgarmaydi):**
- KDT ning hech narsasi o'zgartirilmaydi, nomi ham. Faqat `plugin\` ichiga yangi fayllar qo'shiladi.
- KDT va MebeliX teng. HASP / litsenziya / `锁机` ga, KDT ning MySQL bazasiga, PLC porti COM2 ga tegilmaydi.
- Harakat tugmalarini (Пуск, В ноль, Ручной) faqat operator bosadi.
- KDT ni yopish va ochish faqat sizning ruxsatingiz bilan.

## 1. Hozirgi holat

| Nima | Holat |
|---|---|
| Stanok paketi `11_stanok_paket_v7\` | Tayyor. 4 ta fayl, MD5 jadvali `URNATISH.md` da. |
| `0_MebelixBoot.dll` | GitHub Actions'da yig'ilgan (MX Kroy `build/boot-dll`). Stendda KDT ning `LoadPlugins` kodi yukladi. |
| Plagin | Stendda sinalgan: ranglar, bosim, jurnal, MES qoidasi, ishlar navbati (`Открыть` ni operator bosadi), chek. |
| MES server qismi | PR #41 (va undan oldingi #35–#40). Hali merge qilinmagan — 2-bosqich shunga bog'liq. |
| Stanokdagi VC++ 2019 x86 runtime | Bor (14.20) — boot DLL uchun kerak, avval tekshirilgan. |

## 2. Ikki bosqich

| Bosqich | Nima | Bog'liqligi | Stanok to'xtashi |
|---|---|---|---|
| **1. O'rnatish (MES o'chiq)** | Plagin o'rnatiladi, `MesYoqilgan=0`. Ranglar, ko'rsatkich, bosim relesi va arra hisobi ishlaydi. MES ga hech narsa ketmaydi. | Hech narsaga — **hozir qilsa bo'ladi** | **30–45 daqiqa** |
| **2. MES yoqish** | `MesYoqilgan=1`: arrachi kirishi, jurnal, ishlar navbati, chek. | PR #35–#41 merge + deploy, buxgalter «messiz» schyoti | 20–30 daqiqa |

## 3. 1-bosqich: to'xtash rejasi

**Vaqt:** smena oxiri, tushlik yoki dam olish kuni — siz tanlaysiz. Stanokda yarim kesilgan list qolmasin.

| Vaqt | Kim | Nima |
|---|---|---|
| Bir kun oldin | Siz | Vaqtni belgilaysiz va operatorga aytasiz. Paket fleshkada stanokka olib boriladi (`D:\MebeliX_KDT\paket_v7\`). |
| T − 15 daq | Stanokdagi Claude | **0-qadam (faqat o'qish):** KDT papkasi, `plugin\` tarkibi, eski fayllar, VC++ runtime, paket MD5. KDT ishlayveradi. Kutilgandan farq bo'lsa — to'xtaydi va ofisga yozadi. |
| T0 | Operator | Joriy ishni tugatadi. Stanok bo'sh. **Sizning ruxsatingiz bilan** KDT ni yopadi. |
| T + 5 | Stanokdagi Claude | **1-qadam:** eski MebeliX fayllari (V4) → `D:\MebeliX_KDT\zaxira\v4_v6_eski\`. KDT ning 3 ta `*Interface.dll` iga tegilmaydi. |
| T + 10 | Stanokdagi Claude | **2-qadam:** V7 nusxalanadi, MD5 lar jadval bilan solishtiriladi. |
| T + 12 | Operator | **Ruxsat bilan** KDT ni ochadi. |
| T + 13 | Stanokdagi Claude | **3-qadam:** 15 s kutadi va jurnalda `MUVAFFAQIYAT` qatorini tekshiradi. |
| T + 15 … T + 40 | Operator, Claude kuzatadi | **4-qadam: sinov kesish** (oddiy ish fayli). Tekshiriladi: KDT ning hamma funksiyasi avvalgidek, «MebeliX» tugmasi, xaritadagi ranglar va ko'rsatkich. Bosim «ochiq» → bitta listda «Avto». |
| T + 45 | Operator | Odatdagi ish davom etadi. Natija `natija\HISOBOT_V7.md` da. |

To'xtash vaqtida faqat shu arra turadi, boshqa postlar ishlayveradi. Kesilishi kerak bo'lgan shoshilinch ishni to'xtashdan
oldin kesib qo'ying.

**Qaytarish (≈5 daqiqa)** — agar KDT yopilib qolsa, qotsa yoki xato oynasi chiqsa (`CLAUDE.md` dagi E holati), DARHOL:
1. KDT yopiladi.
2. `plugin\0_MebelixBoot.dll` va `plugin\MebeliX\` → `D:\MebeliX_KDT\zaxira\v7_olingan\`.
3. KDT ochiladi — avvalgi holatda.

Yengilroq yo'l: `plugin\MebeliX\mebelix_kdt.ini` da `Yoqilgan=0` (plagin yuklanadi, lekin hech narsa qilmaydi).

## 4. Kim nima qiladi

| Kim | Vazifasi |
|---|---|
| Siz | Vaqtni tanlaysiz. KDT ni yopish va ochishga ruxsat berasiz. Operatorga aytasiz. Natijani tasdiqlaysiz. |
| Operator | Ishni tugatadi, KDT ni yopadi va ochadi, sinov kesishni qiladi. Stanok tugmalarini faqat u bosadi. |
| Stanokdagi Claude (VS Code) | `11_stanok_paket_v7\CLAUDE.md` bo'yicha 0–4 qadamlar, `HISOBOT_V7.md`, jurnallar. |
| Ofisdagi Claude | Masofadan kuzatadi (Remote Control / sessiyalar orasida xabar). Jurnalni tahlil qiladi, muammoda qaror taklif qiladi. |

## 5. 2-bosqich: MES yoqish (server tayyor bo'lgach)

Oldindan (stanok to'xtamaydi):
1. Dasturchilar PR #35–#41 ni ko'rib chiqadi, merge va deploy qiladi (#41 — patch: `KDT PILNIY SENTR UCHUN MES ga/`).
2. Buxgalter Buxgalteriya → Qoidalar da `messiz` schyotini qo'yadi. Ungacha ushlanma yo'q, summa hodim qarzi bo'lib turadi.
3. MES da shu arra uchun stanok va agent tokeni (ARRA posti).
4. MES chekini stanok printeridan chiqarish uchun stanok kompyuterida MebeliX agenti kerak (hozir yo'q). Agentsiz MES cheki
   chiqmaydi, plagin cheki esa chiqadi.

Stanokda (20–30 daqiqa, KDT qayta ochiladi — ruxsat bilan):
1. `mebelix_kdt.ini`:
   - `MesYoqilgan=1`;
   - `MesToken=<token>` (agent bo'lmasa);
   - `StanokNomi=<MES dagi nomi>`;
   - `ChekLokal` — 7-bo'limdagi 3-savolga qarab.
2. Sozlamalar → «Sinov cheki» — printer va chek ko'rinishi.
3. Arrachi kiradi → bitta MES ishi va bitta fleshka fayli kesiladi. Tekshiriladi:
   - chek;
   - jurnal MES ga keldi (`/messiz-ish/zanjir`);
   - ishlar navbati;
   - «KDT ga yuklash» → operator «Открыть» ni bosadi.

## 6. Paketni yetkazish

Paket fleshkaga ko'chiriladi va stanokda `D:\MebeliX_KDT\paket_v7\` ga qo'yiladi. Stanokdagi Claude 0-qadamda MD5 larni
`URNATISH.md` jadvali bilan solishtiradi. Mos kelmasa, o'rnatilmaydi.

## 7. Sizdan javob kerak

1. **1-bosqich qachon?** Sana va soat (smena oxiri / tushlik / dam olish kuni).
2. **Paketni fleshkada olib borasizmi?** Yoki stanokdagi Claude sessiyasi orqali boshqa yo'l bilan yuboraymi?
3. **KDT hozir stanokda o'zi yorliq (chek) chiqaradimi?** KDT sozlamasida `PrintMode=1` bor, lekin ma'nosi aniq emas.
   - Chiqarsa: bizning chek bilan ikkita chek chiqadi. Qaysi biri qolsin?
   - KDT sozlamasini biz o'zgartirmaymiz.
4. **MES cheki uchun stanok kompyuteriga MebeliX agentini o'rnatamizmi?** U KDT ga tegmaydi, alohida dastur.
5. Stanokdagi Claude sessiyasi tayyormi (VS Code ochiq, Remote Control yoqilgan)?
