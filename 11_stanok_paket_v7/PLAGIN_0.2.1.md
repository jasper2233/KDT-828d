# Plagin 0.2.1 — stanokdagi Claude uchun (2026-12-17, ofis «Papka mazmuni»)

## Nima tuzatildi (sening 4-qadam topilmalaring bo'yicha)
1. **Ranglar va o'q (✗ 3, 4) — kesish xaritasiga ulanish.**
   - Sabab: `Qatlam.cs` KDT ning YOPIQ maydonlarini nom bo'yicha olgan. KDT 3.0.2.2 da ularning nomi chalkashtirilgan
     (`panelDraw`, `opb`, `PanelColor` — private; `graphic` — protected).
   - Endi maydonlar avval nom, keyin TUR bo'yicha topiladi: OpBoardDraw, Graphics, OpBoardInfoBase/OpBoardStruct, PanelColorSetting.
   - Hodisa nom yoki imzo `(TargetBoard, ref string)` bo'yicha topiladi.
   - Ochiq a'zolar (`GetTargetBoardShowCode`, `machiningColor`, `NextMachiMiddleBoard` …) nomi saqlangan, ular o'zgarmadi.
   - Bu **avto bosimning oldindan almashishini** ham tuzatadi: «Keyingi polosa» shu ulanishdan olinadi.
2. **Podrezka:**
   - sukut `doim` (egasi 17.12: kesishda podrezka doim yoniq);
   - `btnScoringSaw` ning IsWorking / CursorSwitch / ControlState / rangi o'zgarsa, jurnalga
     `btnScoringSaw o'zgardi: …` yoziladi (avto rejimni keyin shu bo'yicha to'g'rilaymiz).
3. **Tekstura — listniki (egasi 17.12):**
   - Egasi: «tekstura butun listga nisbatan. Teksturali listdan kesilgan detal teksturasiz bo'lmaydi. Detal listdan qanday
     bichilgan bo'lsa, teksturasi o'sha yo'nalishda qoladi.» Burib joylashtirilgan detalda ham chiziq LIST bo'ylab boradi.
   - Teksturali listning HAMMA detaliga plagin tekstura chizig'ini chizadi (chiqindi va qoldiqqa chizmaydi).
     Chiziq ingichka (1 px), uzluksiz, biroz to'lqinli, to'q kulrang. Detal chetidagi ajratish chiziqlariga o'xshamaydi.
     Chiziqlar 100 mm to'r bo'yicha, qo'shni detallarda davom etadi. KDT chizib bo'lgach chiziladi.
   - List teksturalimi: undagi yoki shu fayldagi xuddi shu materialning biror detali teksturali bo'lsa (`texture="1"` yoki MES).
     Teksturasiz (bir xil rangli) listda chiziq yo'q.
   - Yo'nalish: listdagi teksturali detallardan aniqlanadi. Ular burilmaydi, bo'yi (`<parts>` dagi `l`) list teksturasi bo'ylab.
     Ular bo'lmasa, listning uzun tomoni olinadi.
   - KDT ning o'z ingichka kumush shtrixi (faqat `texture="1"` detallarda) KDT qoidasi bilan chiziladi. MX Kroy burib yozgan
     listda (masalan panel `l=1830 w=2750`) u NOTO'G'RI yo'nalishda chiqadi. Bizniki to'g'ri. KDT nikiga tegilmaydi.
   - Jurnalda har list uchun bir marta: `Tekstura: <fayl> list panelN (EnxBo'y) — vertikal|gorizontal (teksturali detallar A:B | listning uzun tomoni)`.
   - Sozlamalar → «Kesish xaritasi» → «Tekstura chiziqlari: avto / hammasi / ochiq». Sukut `avto` (faqat teksturali listlar).
     ini: `TeksturaChiziq=`.
   - Yangi MX Kroy fayli `1308 Diyor LDSP Djekson tyomniy` (egasi yubordi):
     - 65 detal `texture="1"`, 25 teksturasiz (13 tasi burilgan);
     - stendda panel1 vertikal (5:0), burilgan panel5 gorizontal (0:9);
     - teksturasiz XDF fayli (1341 Akmal) — chiziq yo'q.
     - Rasm: `chek_namunalari\4_stend_xarita_tekstura_1308.png`.
   - Stanokda tekshir:
     - shu faylni KDT da ochganda teksturali listning har detalida to'lqinli chiziq bormi;
     - burilgan detalda (880×116) chiziq list bo'ylabmi;
     - burilgan listda (2750 ekranda gorizontal) chiziq 2750 bo'ylabmi.
     - Rasmga ol, jurnal qatorlarini yoz.
4. **Sozlamalar oynasi:**
   - bosim rejimi, ogohlantirish birligi va podrezka metraji — ro'yxat, noto'g'ri qiymat yozib bo'lmaydi;
   - o'zgarish saqlanmay oyna yopilsa, «Saqlansinmi?» deb so'raydi.

Stend:
- PanelCut nusxasida 5 ta maydon nomi chalkashtirildi;
- ikkala xarita paneli ulandi, ranglar (sariq/yashil/binafsha/firuza/jigarrang) chiqdi;
- «Keyingi polosa eni (oldindan)» topildi;
- V7 rejimlari (birlashgan KDT, boot, MES, UI) — hammasi ✓.

## Faqat BITTA fayl almashadi
| Fayl | Hajm | MD5 |
|---|---|---|
| `plugin\MebeliX\Mebelix.KdtQoshimcha.dll` (0.2.1) | 201728 | A73D944ABF89C4ADD414564675B1ACDA |

`0_MebelixBoot.dll` va `Mebelix.Yuklovchi.dll` (0.3, A0E564E9…) o'zgarmaydi.

## Qadamlar
1. MD5 ni tekshir.
2. Stanok bo'sh bo'lsin va egasidan KDT ni yopishga RUXSAT so'ra (DLL KDT jarayonida band).
3. KDT yopilgach:
```powershell
$kdt = "D:\MachineryClientElectronicSaw"; $p = "<fleshka>\V7_UZGARISH"; $z = "D:\MebeliX_KDT\zaxira\plagin_0.2.0"
New-Item -ItemType Directory -Force $z | Out-Null
Copy-Item "$kdt\plugin\MebeliX\mebelix_kdt.ini" "$z\" -Force
Move-Item "$kdt\plugin\MebeliX\Mebelix.KdtQoshimcha.dll" "$z\" -Force
Copy-Item "$p\plugin\MebeliX\Mebelix.KdtQoshimcha.dll" "$kdt\plugin\MebeliX\" -Force
# Podrezka: egasi «doim» dedi. 0.2.0 ini ga PodrezkaManba=avto ni yozib qo'ygan — sukut ishlamaydi, ini da o'zgartiramiz (bizning fayl):
(Get-Content "$kdt\plugin\MebeliX\mebelix_kdt.ini") -replace '^PodrezkaManba=.*$', 'PodrezkaManba=doim' | Set-Content "$kdt\plugin\MebeliX\mebelix_kdt.ini" -Encoding UTF8
Select-String -Path "$kdt\plugin\MebeliX\mebelix_kdt.ini" -Pattern "PodrezkaManba|BosimRejim|MesYoqilgan|ChekLokal"
Get-ChildItem "$kdt\plugin" -Recurse -File | ForEach-Object { "{0} {1} {2}" -f $_.FullName, $_.Length, (Get-FileHash $_.FullName -Algorithm MD5).Hash }
```
   Eslatma: ini da `PodrezkaManba` qatori bo'lmasa, `Add-Content` bilan `PodrezkaManba=doim` ni qo'sh. Boshqa qatorlarga tegma.
4. Egasi ruxsati bilan KDT ni och. 20 soniyadan keyin `<sana>.log` ni o'qi.

## Kutilgan jurnal
```
MebeliX qo'shimcha 0.2.1 yuklandi …
Xarita maydonlari: chizuvchi=<nom>, graphic=<nom>, opb=<nom> : OpBoardInfoSelect|…, rang=<nom>, hodisa=GetTargetBoardShowCode
Xarita paneli ulandi: PanelSaw.PanelCut.OpBoardImage (<panel nomi>)
Arra paneli chizuvchisi topildi: PanelSaw.BoardCut.CutBoardDraw
```
- Xarita ulanmasa: jurnalda `Xarita paneli ulanmadi: <tur> (<panel>): <sabab>` va `tarkibi: …` bo'ladi. Shu qatorlarni TO'LIQ ofisga yubor.
- Kesishda: `Polosa: …`, `Keyingi polosa: …`, `Keyingi polosa eni (oldindan): …`.
  Ranglar: kesilayotgan detal sariq, kesilgan yashil. KDT ning qizil uchburchagi yonida miltillovchi o'q.
- Avto bosim: `Bosim -> …` polosa boshlanishidan OLDIN yozilishi kerak.
  Avto bilan kesish faqat egasi ruxsati bilan; avval 1 list bosim o'chiq holda.

Keyin 4-qadamni (3, 4, 6, 8–10 bandlar) va 5-qadamni (chek) davom ettir. Natija: `natija\HISOBOT_V7.md` va ofisga SendMessage.
