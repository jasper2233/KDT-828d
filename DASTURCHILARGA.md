# Dasturchilarga: KDT ning qolgan ikki qismi `dev` uchun

Asos: `dev`, commit `be62c7bd` (2026-12-19). PR #41 dan `dev` ga hali tushmagan ikki qism shu yerda to'liq tayyor.

## Qo'shish

```bash
git checkout dev && git pull
git checkout -b feat/kdt-chek-qoldiq
git am MES_server/dev_uchun/000*.patch
```

`git am` toza `dev` nusxasida sinalgan. `dev` bundan keyin o'zgargan bo'lsa: `git am -3 …`.
`hammasi_bitta.patch` — o'sha o'zgarishlar bitta faylda (`git apply`).

**Migratsiya yo'q**, yangi sozlama ham yo'q.

## Ichida nima bor

| Commit | Nima |
|---|---|
| 1 | `GET /bridge-agents/kdt-cheklar-oldindan`: MES chizgan sanasiz cheklar. Plagin ularni oldindan oladi va detal MES siz kesilsa ham aynan MES cheki chiqadi. Serverdan qayta chiqariladigan stanok cheki ham MES maketida. |
| 2 | Omborga qoldiq: stanokda «QOLDIQ» cheki chiqqach keladigan `qoldiq` yozuvi MX bo'lagining bitta donasini `kutish` dan `ombor` ga o'tkazadi. |
| 3 | `docs/03`, `docs/16` va qayta yaratilgan frontend klienti. |

`ombor/service.py` va `integratsiya/service.py` ga faqat ochiq modellar eksporti qo'shildi (modul chegarasi qoidasi uchun).

## Diqqat

- **Tartib:** 2-qism serverga stanokda MES va chek yoqilishidan **oldin** chiqsin. Undan oldin qabul qilingan `qoldiq` yozuvi
  qayta ishlanmaydi, bo'lak «kutilmoqda» holatida qoladi.
- **Tuzatilgan xato:** bitta listni arra skani (`map.done`) ham, chek ham xabar qiladi. PR #41 dagi eski kodda kartadan ikki list
  kesilsa, hali kesilmagan bo'lak ham omborga o'tib ketardi. Bu yerda tuzatilgan. Shuning uchun PR #41 papkasidagi
  `ozgarishlar.patch` ni emas, **shu patchlarni** oling. Qo'shilgach PR #41 ni yopish mumkin.
- `dev` dagi `kdt_ish_oracle.py` hozir 59/61: 14-band sanaga bog'liq edi. Shu patchda tuzatilgan.

## Tekshirilgan (patch tushirilgan toza `dev` da)

| Tekshiruv | Natija |
|---|---|
| `kdt_ish_oracle.py` (yangi Postgres bazasi) | 74/74 |
| `tannarx`, `arra_tig_tasdiq`, `figura_chek`, `mijoz_qoldiq` oracle | 26/26, 14/14, 22/22, 12/12 |
| `ruff check`, `ruff format`, `mypy app` | toza |
| `check_module_boundaries.py` | 0 ta buzilish |
| `alembic check` | model va migratsiya mos |
| `biome ci`, `npm run build` | toza |

`bux`, `kassa` va `kroy_yuborish` oracle'lari sinov bazasida ishga tushmadi. O'zgartirilmagan `dev` da ham aynan shu xato chiqdi.
Haqiqiy stanok bilan MES aloqasi hali sinalmagan: stanokda MES yoqilmagan.
