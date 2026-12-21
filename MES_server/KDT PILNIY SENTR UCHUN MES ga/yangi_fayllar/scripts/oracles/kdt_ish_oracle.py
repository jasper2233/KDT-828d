"""KDT pilniy sentr plagini — ish jurnali, MES siz ish, ishlar navbati (egasining qarori 2026-12-17).

Kirish ma'lumoti — HAQIQIY plagin jurnali: `fixtures/kdt_ish/stend_jurnal.jsonl` (C# plagin stendda yozgan,
`07_mebelix_kdt_plugin/src/Hisob.cs`): arrachi kirmasdan 1 list + 2 MES detali kesildi, keyin kirdi (arrachi_id=7),
keyin yana 1 detal (skan bilan). Qolgan yozuvlar shu yerda plagin formatida davom ettiriladi.

Tekshiriladigan xulq (hammasi HAQIQIY handler va Postgres orqali):

    1) plagin jurnali qabul qilinadi, zanjir (C# xeshi) to'g'ri — `zanjir=ok`
    2) takror yuborilgan partiya — hammasi `takror`, hech narsa ikki marta yozilmaydi
    3) `holat` -> andon_event (OYY), `stat` -> machine_saw_stat + tig' hisobi
    4) kirmasdan qilingan ish — bitta `messiz_ish` (kirmasdan), kirgan arrachiga yozilgan
    5) MES siz kesilgan MES detallari «kesildi» (haqsiz skan) va ish haqiga KIRMAYDI
    6) kirib turib begona fayl kesildi — `messiz_ish` (begona) va stavka bo'yicha summa
    7) zanjir uzilsa (yozuv o'chirilgan) — `zanjir=uzilgan`, yozuv baribir saqlanadi
    8) kassaga qisman to'lov — qoldiq kamayadi; storno — qaytadi
    9) ushlanmaga — to'lanmagan qoldiq ish haqidan ushlanadi
   10) ishlar navbati: prioritet tartibi, mijoz nomi, KDT fayli; fayl yuklab olinadi
   11) buzuq qator butun partiyani yiqitmaydi (`buzuq`)
   12) buxgalter «messiz» schyotini tasdiqlamaguncha — ushlanma yo'q, kassaga to'lov 422, summa hodim qarzida
   13) chek: stanokda chiqqan chek QR'i saqlanadi; MES nusxasi QR'i bo'lsa AYNAN o'sha nusxa «kesildi» bo'ladi;
       cheklar QR / № / fayl bo'yicha topiladi va printer agentiga qayta chiqariladi (KDT cheki — PNG)
   14) MES detali stavkasi yozilmagan bo'lsa 0 (ushlanmaydi); hodimga alohida stavka (chora) faqat o'shaniki
   15) MES cheklari oldindan: faqat chek chiqmagan nusxalar, SANASIZ (stanok kesilgan vaqtni o'zi yozadi);
       stanok cheki MES maketida

Yurgizish (lokal SINOV bazasi, prod EMAS — skript jadvallarni TRUNCATE qiladi):
    cd backend && POSTGRES_SERVER=localhost POSTGRES_DB=mebelix_kdt_test UPLOAD_DIR=/tmp/kdt_uploads \\
      uv run python ../scripts/oracles/kdt_ish_oracle.py
"""

import asyncio
import base64
import hashlib
import io
import json
import uuid
from datetime import date, datetime, timedelta
from decimal import Decimal
from pathlib import Path
from typing import Any
from uuid import uuid4

from fastapi import HTTPException
from PIL import Image
from sqlalchemy import func, select, text
from starlette.requests import Request

from app.core.config import TASHKENT_TZ, upload_root
from app.core.db import local_session
from app.core.utils import queue
from app.models import (
    AndonEvent,
    BridgeAgent,
    Client,
    Employee,
    Machine,
    MachineSawStat,
    Order,
    OrderFile,
    Part,
    PartInstance,
    PartRoute,
    Post,
    Product,
    Scan,
    User,
    WasteItem,
    WorkSession,
)
from app.models.enums import FileKind, OrderPriority, OrderStatus, PostCode, PostUnit, UserRole
from app.modules.buxgalteriya.models import BuxQoida
from app.modules.integratsiya.models import KroyLoyiha
from app.modules.kassa import services as kassa
from app.modules.kdt_ish import service as s
from app.modules.kdt_ish.chek import ChekData, render_chek_png
from app.modules.kdt_ish.models import KdtHaqsizSkan, KdtIshYozuv, KdtZanjir, MessizIsh, MessizStavka
from app.modules.kdt_ish.routes import (
    KdtIshPush,
    MessizTolovIn,
    bridge_kdt_cheklar_oldindan,
    bridge_kdt_ish,
    bridge_kdt_ish_fayl,
    bridge_kdt_ishlar,
    kdt_chek_chiqar,
    kdt_cheklar,
    messiz_hodimlar,
    messiz_tolov,
)
from app.modules.ombor.models.bolak import KUTISH, OMBOR, OmborBolak, OmborBolakYorliq
from app.modules.tannarx import services as tannarx
from app.modules.tannarx.models import IshStavka
from app.services.labels import SANA_JOYI, load_label_data, render_label_png
from app.services.scanning import active_session, record_scan_at
from app.tasks import print_queue_key

FIXTURE = Path(__file__).parent / "fixtures" / "kdt_ish" / "stend_jurnal.jsonl"
#: 13) da chizilgan KDT cheki — ko'z bilan tekshirish uchun (`UPLOAD_DIR` ichida, repo'ga tushmaydi)
CHEK_PNG = upload_root() / "kdt_chek_namuna.png"
TOKEN = "kdt-sinov-token"
AUTH = f"Bearer {TOKEN}"
natija: list[tuple[str, object, object]] = []


def tekshir(nom: str, olingan: object, kutilgan: object) -> None:
    natija.append((nom, olingan, kutilgan))


def _so_rov() -> Request:
    return Request({"type": "http", "method": "POST", "path": "/", "headers": [], "client": ("127.0.0.1", 0)})


class SoxtaNavbat:
    """arq/Redis o'rniga: chop etish topshiriqlari shu yerda qoladi (worker yo'q)."""

    def __init__(self) -> None:
        self.lpush_lar: list[tuple[str, str]] = []
        self.vazifalar: list[tuple[str, tuple[Any, ...]]] = []

    async def lpush(self, kalit: str, qiymat: str) -> int:
        self.lpush_lar.append((kalit, qiymat))
        return len(self.lpush_lar)

    async def enqueue_job(self, fn: str, *args: Any, **_kw: Any) -> None:
        self.vazifalar.append((fn, args))


class Jurnal:
    """Plagin `Hisob.Yoz` ning Python nusxasi — fixture zanjirini davom ettiradi."""

    def __init__(self, qatorlar: list[dict[str, Any]]) -> None:
        oxirgi = json.loads(qatorlar[-1]["m"])
        self.seq, self.h = int(oxirgi["seq"]), qatorlar[-1]["h"]

    def yoz(self, tur: str, mes: bool, arrachi: int | None, lokal_chek: bool = False, **m: Any) -> dict[str, str]:
        """`lokal_chek` — plagin chekni o'zi chiqardi, QR'da MES nusxasi yo'q: `MXKDT:<yozuv id>`."""
        self.seq += 1
        yid = uuid.uuid4().hex
        if lokal_chek:
            m["chek"] = s.CHEK_PREFIKS + yid
        y = {
            "id": yid,
            "seq": self.seq,
            "vaqt": datetime.now(TASHKENT_TZ).isoformat(timespec="milliseconds"),
            "tur": tur,
            "mes": mes,
            "arrachi_id": arrachi,
            **m,
            "oldingi": self.h,
        }
        tana = json.dumps(y, ensure_ascii=False, separators=(",", ":"))
        self.h = hashlib.sha256(f"{y['oldingi']}|{tana}".encode()).hexdigest()[:32]
        return {"m": tana, "h": self.h}


async def main() -> None:  # noqa: C901 — bitta zanjir
    qatorlar = [json.loads(q) for q in FIXTURE.read_text(encoding="utf-8").splitlines() if q.strip()]
    async with local_session() as db:
        for jadval in (
            "ombor_bolak_yorliq", "ombor_bolak", "kroy_loyiha", "waste_item",
            "ish_haqi_ushlanma", "messiz_tolov", "kdt_haqsiz_skan", "messiz_ish", "messiz_stavka", "kdt_ish_yozuv",
            "kdt_zanjir", "machine_saw_stat", "andon_event", "kassa_taqsimot", "kassa_order", "scan", "work_session",
            "order_file", "part_route", "part_instance", "part", "product", '"order"', "bridge_agent", "machine",
            "employee", "client", "post", '"user"',
        ):  # fmt: skip
            await db.execute(text(f"TRUNCATE {jadval} RESTART IDENTITY CASCADE"))
        # Buxgalter qoidasi oldingi yurgizishdan qolmasin (boshqa qoidalarga tegilmaydi)
        await db.execute(text("DELETE FROM bux_qoida WHERE kalit = 'messiz'"))
        await db.commit()

        arra = Post(code=PostCode.ARRA, name="Arra", order_index=1, unit=PostUnit.M2)
        db.add(arra)
        await db.flush()
        stanok = Machine(name="KDT-1", post_id=arra.id)
        db.add(stanok)
        # Plagin jurnalidagi arrachi_id = 7: oldin 6 ta hodim
        for i in range(6):
            db.add(Employee(full_name=f"Hodim {i + 1}", badge_id=uuid4().hex, assigned_post_ids=[]))
        await db.flush()
        arrachi = Employee(full_name="Sinov Arrachi", badge_id=uuid4().hex, assigned_post_ids=[arra.id])
        mijoz = Client(full_name="Akmal Soqoq")
        mijoz2 = Client(full_name="Dilshod")
        kassir = User(
            username="kassir1", phone="+998900000031", hashed_password="x", name="Kassir", role=UserRole.KASSIR
        )
        moliya = User(
            username="moliya1", phone="+998900000032", hashed_password="x", name="Moliya", role=UserRole.MOLIYACHI
        )
        db.add_all([arrachi, mijoz, mijoz2, kassir, moliya])
        await db.flush()
        tekshir("arrachi id (plagin jurnalidagi 7)", arrachi.id, 7)
        db.add(
            BridgeAgent(
                name="KDT-1 plagin", token_hash=hashlib.sha256(TOKEN.encode()).hexdigest(), machine_id=stanok.id
            )
        )
        # MES buyurtmasi B-1 (plagin faylidagi mebelix_order) — 3 detal; 3-si hali kesilmagan
        b1 = Order(
            number="B-1", client_id=mijoz.id, status=OrderStatus.PRODUCTION, priority=OrderPriority.MEDIUM,
            project_name="B-1",
        )  # fmt: skip
        b2 = Order(
            number="B-2", client_id=mijoz2.id, status=OrderStatus.PRODUCTION, priority=OrderPriority.URGENT,
            project_name="Shkaf", deadline=date.today(),
        )  # fmt: skip
        db.add_all([b1, b2])
        await db.flush()
        for o in (b1, b2):
            mahsulot = Product(order_id=o.id, code="01", name="Shkaf", count=1)
            db.add(mahsulot)
            await db.flush()
            for label in (114, 115, 116):
                p = Part(
                    order_id=o.id, product_id=mahsulot.id, code=f"01_{label}", name=f"Detal {label}", count=1,
                    length=700, width=500, thickness=16, label_num=label, material_name="LDSP Oq",
                )  # fmt: skip
                db.add(p)
                await db.flush()
                db.add(
                    PartInstance(
                        order_id=o.id,
                        part_id=p.id,
                        instance_no=1,
                        qr_text=f"{o.number}_01_{label}_1",
                        pattern_no=1,
                        cell_index=label,
                    )  # fmt: skip
                )
                db.add(PartRoute(order_id=o.id, part_id=p.id, post_id=arra.id, seq=1, process_code=1, total_required=1))
        # KDT fayli (MX Kroy paketi: kind=STANOK, guruh=saw)
        fayl = upload_root() / "projects" / str(b1.id) / "stanok" / "kdt" / "B-1 LDSP.xml"
        fayl.parent.mkdir(parents=True, exist_ok=True)
        mazmun = '<?xml version="1.0" encoding="utf-8"?><Root><panel1 mebelix_order="B-1"/></Root>'
        fayl.write_text(mazmun, encoding="utf-8")
        sha = hashlib.sha256(mazmun.encode()).hexdigest()
        db.add(
            OrderFile(
                order_id=b1.id,
                kind=FileKind.STANOK,
                path=str(fayl.relative_to(upload_root())),
                filename="B-1 LDSP.xml",
                size=len(mazmun),
                meta={"guruh": "saw", "sha256": sha, "format_id": "machine:kdt"},
            )  # fmt: skip
        )
        db.add(
            OrderFile(
                order_id=b1.id,
                kind=FileKind.STANOK,
                path="projects/x/stanok/tpa/B-1.tpa",
                filename="B-1.tpa",
                meta={"guruh": "cnc"},
            )  # fmt: skip
        )
        # Stavkalar (moliya): begona — 10 000 so'm/m², 500/detal, 2 000/list; MES buyurtmasi (`mes_*`) YOZILMAGAN —
        # egasi: MES siz kesilgan MES detallari uchun ushlanmaydi (stavka yo'q = 0)
        kecha = date.today() - timedelta(days=30)
        for turi in ("kirmasdan", "begona"):
            for birlik, narx in (("m2", 10000), ("detal", 500), ("list", 2000)):
                db.add(MessizStavka(turi=turi, birlik=birlik, narx=Decimal(narx), amal_boshi=kecha))
        # Arrachi plaginga kirdi (`/session` natijasi): aktiv asosiy smena
        db.add(WorkSession(employee_id=arrachi.id, machine_id=stanok.id, post_id=arra.id))
        await db.commit()
        arrachi_id, stanok_id, b1_id, moliya_id = arrachi.id, stanok.id, b1.id, moliya.id
        b2_id = b2.id

    # 1) haqiqiy plagin jurnali
    async with local_session() as db:
        r = await bridge_kdt_ish(db, KdtIshPush(yozuvlar=qatorlar), authorization=AUTH)
    tekshir("1) qabul", r.qabul, 7)
    tekshir("1) zanjir (C# xeshi Python da)", r.zanjir, "ok")
    tekshir("1) MES siz kesilgan MES detallari belgilandi", r.belgilandi, 2)
    async with local_session() as db:
        tekshir("3) andon_event (holat)", await db.scalar(select(func.count()).select_from(AndonEvent)), 1)
        q = (await db.execute(select(MessizIsh).where(MessizIsh.turi == "kirmasdan"))).scalar_one()
        tekshir("4) kirmasdan: egasi", q.employee_id, arrachi_id)
        tekshir(
            "4) kirmasdan: MES detali / m²", (q.mes_detal_soni, q.mes_m2, q.mes_list_soni), (2, Decimal("0.485"), 1)
        )
        tekshir("4) kirmasdan: summa (mes_* stavkasi yozilmagan = 0)", (q.summa, q.stavkasiz), (Decimal("0.00"), False))
        tekshir("4) kirmasdan: holat", (await s.holat_xulosa(db, [q.id]))[q.id], "ushlanmaydi")
        kirmasdan_id = q.id
        tekshir("5) haqsiz skanlar", await db.scalar(select(func.count()).select_from(KdtHaqsizSkan)), 2)
        tekshir("5) skanlar", await db.scalar(select(func.count()).select_from(Scan)), 2)
        bugun = datetime.now(TASHKENT_TZ).date()
        tekshir("5) ish haqiga kirgan skanlar", len(await tannarx.skan_haqlari(db, bugun, bugun)), 0)
        natijalar = [
            y.natija
            for y in (await db.execute(select(KdtIshYozuv).order_by(KdtIshYozuv.seq))).scalars()
            if y.natija is not None
        ]
        print("   yozuv natijalari:", natijalar)

    # 2) takror
    async with local_session() as db:
        r = await bridge_kdt_ish(db, KdtIshPush(yozuvlar=qatorlar), authorization=AUTH)
    tekshir("2) takror partiya", (r.qabul, r.takror), (0, 7))

    # 3, 6) davomi: begona fayl (MES ga kirib turib) va daqiqalik statistika
    j = Jurnal(qatorlar)
    davom = [
        j.yoz(
            "list",
            True,
            arrachi_id,
            fayl="Fleshka stol.xml",
            material="LDSP",
            uzunlik=2800,
            eni=2070,
            buyurtma="",
            mes_fayl=False,
        ),
        j.yoz(
            "detal",
            True,
            arrachi_id,
            fayl="Fleshka stol.xml",
            detal_id="A1",
            uzunlik=1000,
            eni=500,
            label=0,
            buyurtma="",
            skan=False,
        ),
        j.yoz(
            "stat",
            True,
            arrachi_id,
            asosiy_m=12.5,
            podrezka_m=12.5,
            ish_soniya=60,
            holat="processing",
            kdt_hisoblagich=112.5,
        ),
        {"m": "buzuq", "h": "0" * 32},
    ]
    async with local_session() as db:
        r = await bridge_kdt_ish(db, KdtIshPush(yozuvlar=davom), authorization=AUTH)
    tekshir("11) buzuq qator", (r.qabul, r.buzuq, r.zanjir), (3, 1, "ok"))
    async with local_session() as db:
        b = (await db.execute(select(MessizIsh).where(MessizIsh.turi == "begona"))).scalar_one()
        tekshir("6) begona: list/detal/m²", (b.list_soni, b.detal_soni, b.m2), (1, 1, Decimal("0.500")))
        tekshir("6) begona: summa = 2000 + 500 + 0.5×10000", b.summa, Decimal("7500.00"))
        st = (await db.execute(select(MachineSawStat))).scalar_one()
        tekshir("3) machine_saw_stat", (st.asosiy_m, st.ish_soniya, st.holat), (Decimal("12.50"), 60, "processing"))
        m = await db.get(Machine, stanok_id)
        assert m is not None
        tekshir("3) tig' hisobi", m.tig_metr, Decimal("12.5"))
        begona_id = b.id

    # 7) zanjir uzildi: bitta yozuv «o'chirilgan»
    j.yoz("detal", True, arrachi_id, fayl="x.xml", detal_id="Z", uzunlik=100, eni=100, label=0, buyurtma="", skan=False)
    uzuk = [j.yoz("list_tugadi", True, arrachi_id, fayl="x.xml")]
    async with local_session() as db:
        r = await bridge_kdt_ish(db, KdtIshPush(yozuvlar=uzuk), authorization=AUTH)
        z = (await db.execute(select(KdtZanjir))).scalar_one()
    tekshir("7) zanjir uzildi", (r.qabul, r.zanjir, r.uzilishlar), (1, "uzilgan", 1))
    print("   uzilish sababi:", z.oxirgi_uzilish)

    # 12) buxgalter schyotni tasdiqlamagan: ushlanma yo'q, kassaga to'lov 422, summa hodimning bo'ynida
    async with local_session() as db:
        tekshir("12) schyot yo'q", await s.schyot(db), None)
        tekshir("12) ushlanmaga — bo'sh", await s.ushlanmaga(db, date.today()), ([], []))
        kassir_u = await db.get(User, moliya_id)
        assert kassir_u is not None
        try:
            await messiz_tolov(db, kassir_u, begona_id, MessizTolovIn(summa=Decimal(1000), hisob="karta"), _so_rov())
            tekshir("12) kassaga to'lov rad etildi", "qabul qilindi", 422)
        except HTTPException as e:
            tekshir("12) kassaga to'lov rad etildi", e.status_code, 422)
        hq = await messiz_hodimlar(db, kassir_u)
        tekshir("12) hodimlar: schyot", hq.schyot, None)
        tekshir(
            "12) hodim qarzi (ishlar, kirmasdan, begona, mes_detal, detal, summa, qoldiq)",
            [(h.employee_id, h.ishlar, h.kirmasdan, h.begona, h.mes_detal, h.detal, h.summa, h.qoldiq)
             for h in hq.hodimlar],
            [(arrachi_id, 2, 1, 1, 2, 1, Decimal("7500.00"), Decimal("7500.00"))],
        )  # fmt: skip
        db.add(BuxQoida(kalit="messiz", schyot="9390"))
        await db.commit()
        tekshir("12) buxgalter tasdiqladi", await s.schyot(db), "9390")

    # 8) kassa: qisman to'lov va storno
    async with local_session() as db:
        nat = await kassa.kirim(
            db, maqsad="messiz", tolovlar=[kassa.Tolov(hisob_kod="karta", summa=Decimal(2500))], user_id=None,
            kontragent="Sinov Arrachi", izoh=f"MES siz ish #{begona_id}",
        )  # fmt: skip
        from app.modules.kdt_ish.models import MessizTolov

        db.add(MessizTolov(kassa_order_id=nat.orderlar[0].id, messiz_ish_id=begona_id))
        await db.commit()
        tekshir("8) to'langan", (await s.tolangan(db, [begona_id]))[begona_id], Decimal("2500.00"))
        ush, xato = await s.ushlanmaga(db, date.today())
        tekshir("9) ushlanma (qoldiq)", [(u.employee_id, u.summa) for u in ush], [(arrachi_id, Decimal("5000.00"))])
        tekshir("9) xato yo'q", xato, [])
        sid = nat.orderlar[0].id
        await kassa.storno(db, sid, moliya_id, "sinov")
        await db.commit()
        tekshir("8) storno'dan keyin to'langan", (await s.tolangan(db, [begona_id])).get(begona_id), Decimal("0.00"))
        tekshir("8) holat", (await s.holat_xulosa(db, [begona_id]))[begona_id], "ochiq")
        from app.modules.buxgalteriya import services as bux

        kirim_maqsad = [(m.debet, m.kredit) for m in await bux.maqsadlar(db) if "MES siz ish" in m.izoh]
        tekshir("12) kassa kirimi «messiz» schyotiga (K 9390)", all(k == "9390" for _d, k in kirim_maqsad), True)

    # 10) ishlar navbati va fayl
    async with local_session() as db:
        nav = await bridge_kdt_ishlar(db, authorization=AUTH)
    tekshir("10) navbat tartibi (SHOSHILINCH birinchi)", [(i.navbat, i.raqam, i.mijoz) for i in nav.ishlar],
            [(1, "B-2", "Dilshod"), (2, "B-1", "Akmal Soqoq")])  # fmt: skip
    i1 = next(i for i in nav.ishlar if i.raqam == "B-1")
    tekshir("10) B-1 fayllari (faqat arra)", [(f.nom, f.material, f.sha256 == sha) for f in i1.fayllar],
            [("B-1 LDSP.xml", "LDSP", True)])  # fmt: skip
    tekshir("10) B-1 bajarildi/jami", (i1.bajarildi, i1.jami), (2, 3))
    tekshir("10) B-2 bugun_muddat", next(i for i in nav.ishlar if i.raqam == "B-2").bugun_muddat, True)
    async with local_session() as db:
        fr = await bridge_kdt_ish_fayl(db, b1_id, i1.fayllar[0].id, authorization=AUTH)
    tekshir("10) fayl yuklandi", Path(str(fr.path)).read_text(encoding="utf-8"), mazmun)

    # 9) vedomost: kechagi davr — oddiy (pullik) skan + MES siz ish ushlanmasi; tasdiqlangach qotadi
    async with local_session() as db:
        kecha = datetime.now(TASHKENT_TZ).date() - timedelta(days=1)
        stanok = await db.get(Machine, stanok_id)
        arra = await db.get(Post, stanok.post_id) if stanok else None
        assert stanok is not None and arra is not None
        db.add(IshStavka(post_id=arra.id, narx=Decimal(3000), amal_boshi=kecha - timedelta(days=30)))
        smena = await active_session(db, stanok)
        out = await record_scan_at(
            db, machine=stanok, post=arra, session=smena, qr_text="B-2_01_114_1", client_event_id=uuid4().hex
        )
        out.scan.created_at = datetime.combine(kecha, datetime.min.time(), TASHKENT_TZ) + timedelta(hours=12)
        b = await db.get(MessizIsh, begona_id)
        assert b is not None
        b.kun = kecha
        await db.commit()
        v = await tannarx.vedomost_yarat(db, kecha, kecha, None)
        await db.commit()
        ush = await tannarx.vedomost_ushlanmalari(db, v.id)
        tekshir("9) vedomost ushlanmasi", [(u.employee_id, u.messiz_ish_id, u.summa) for u in ush],
                [(arrachi_id, begona_id, Decimal("7500.00"))])  # fmt: skip
        tekshir("9) vedomost qatori (pullik skan, haqsiz emas)", v.skanlar, 1)
        v = await tannarx.vedomost_tasdiq(db, v.id, moliya_id)
        await db.commit()
        tekshir("9) tasdiqlandi", v.holat, "tasdiqlangan")
        tekshir("9) MES siz ish holati", (await s.holat_xulosa(db, [begona_id]))[begona_id], "ushlandi")
        from app.modules.tannarx.service import ushlanmalar

        tekshir("9) buxgalteriyaga ushlanma (D 6710 — K 9390)", [h.summa for h in await ushlanmalar(db)],
                [Decimal("7500.00")])  # fmt: skip
        ush2, _x = await s.ushlanmaga(db, kecha)
        tekshir("9) qayta ushlanmaydi", ush2, [])

    # 13) chek: har kesilgan detalga chek (egasi: MES ishi ham, tizimsiz ham) — QR saqlanadi, qidiriladi, qayta chiqadi
    cheklar = [
        # MES o'chiq: MES buyurtmasi detali — plagin keshidagi nusxa QR'i bilan chek chiqardi
        j.yoz("detal", False, None, fayl="B-1 LDSP.xml", detal_id="116", uzunlik=700, eni=500, material="LDSP Oq",
              qalinlik=16, label=116, buyurtma="B-1", skan=False, chek="B-1_01_116_1"),
        # MES o'chiq, keshda yo'q — plagin o'z cheki (MXKDT:<id>)
        j.yoz("detal", False, None, lokal_chek=True, fayl="B-2 LDSP.xml", detal_id="115", uzunlik=700, eni=500,
              material="LDSP Oq", qalinlik=16, label=115, buyurtma="B-2", skan=False),
        # MES yoqiq, begona fayl — plagin o'z cheki
        j.yoz("detal", True, arrachi_id, lokal_chek=True, fayl="Fleshka stol.xml", detal_id="A2", uzunlik=600,
              eni=400, material="LDSP", qalinlik=16, label=0, buyurtma="", skan=False),
    ]  # fmt: skip
    a2_chek = json.loads(cheklar[2]["m"])["chek"]
    async with local_session() as db:
        r = await bridge_kdt_ish(db, KdtIshPush(yozuvlar=cheklar), authorization=AUTH)
    tekshir("13) qabul / belgilandi", (r.qabul, r.belgilandi), (3, 2))
    async with local_session() as db:
        yoz = {
            y.malumot.get("detal_id"): y
            for y in (await db.execute(select(KdtIshYozuv).where(KdtIshYozuv.chek.is_not(None)))).scalars()
        }
        tekshir("13) chek saqlandi", {k: v.chek for k, v in yoz.items()},
                {"116": "B-1_01_116_1", "115": json.loads(cheklar[1]["m"])["chek"], "A2": a2_chek})  # fmt: skip
        n116 = (await db.execute(select(PartInstance).where(PartInstance.qr_text == "B-1_01_116_1"))).scalar_one()
        skan116 = await db.scalar(select(func.count()).select_from(Scan).where(Scan.instance_id == n116.id))
        tekshir("13) AYNAN chekdagi nusxa kesildi, MES qayta chiqarmaydi", (skan116, n116.label_printed_at is not None),
                (1, True))  # fmt: skip
        tekshir("13) natija: chek stanokda", "chek stanokda chiqqan" in (yoz["116"].natija or ""), True)
        tekshir("13) natija: MES chekini chiqaring", "MES chekini chiqarib" in (yoz["115"].natija or ""), True)
        foyd = await db.get(User, moliya_id)
        assert foyd is not None
        topildi = await kdt_cheklar(db, foyd, q=a2_chek)
        tekshir("13) qidirish: QR (skaner)", [(c.detal_id, c.chek_turi) for c in topildi], [("A2", "kdt")])
        topildi = await kdt_cheklar(db, foyd, q=f"№ {yoz['A2'].seq}")
        tekshir("13) qidirish: № raqami", [c.detal_id for c in topildi], ["A2"])
        topildi = await kdt_cheklar(db, foyd, q="B-1_01_116_1")
        tekshir("13) qidirish: MES QR", [(c.detal_id, c.chek_turi) for c in topildi], [("116", "mes")])
        topildi = await kdt_cheklar(db, foyd, q="fleshka")
        tekshir("13) qidirish: fayl nomi (A1 cheksiz, A2)", sorted((c.detal_id, c.chek_turi) for c in topildi),
                [("A1", "yoq"), ("A2", "kdt")])  # fmt: skip
        agent_id = await db.scalar(select(BridgeAgent.id))
        nav = SoxtaNavbat()
        queue.pool = nav  # type: ignore[assignment]
        try:
            ch = await kdt_chek_chiqar(db, foyd, yoz["A2"].id, _so_rov())
            tekshir("13) KDT cheki qayta chiqdi", (ch.chek, ch.turi, ch.printer), (a2_chek, "kdt", "KDT-1 plagin"))
            kalit, job = nav.lpush_lar[0]
            tekshir("13) o'sha stanok printeri navbati", kalit, print_queue_key(agent_id or 0))
            png = base64.b64decode(json.loads(job)["png"])
            rasm = Image.open(io.BytesIO(png))
            tekshir("13) chek PNG 80×60 mm (640×480, 1-bit)", (rasm.size, rasm.mode), ((640, 480), "1"))
            CHEK_PNG.parent.mkdir(parents=True, exist_ok=True)
            CHEK_PNG.write_bytes(png)
            ch = await kdt_chek_chiqar(db, foyd, yoz["116"].id, _so_rov())
            tekshir("13) MES nusxasi — rasmiy MES yorlig'i", (ch.turi, nav.vazifalar),
                    ("mes", [("print_label", (n116.id, agent_id))]))  # fmt: skip
            agent = await db.get(BridgeAgent, agent_id)
            assert agent is not None
            agent.can_print = False
            await db.commit()
            try:
                await kdt_chek_chiqar(db, foyd, yoz["A2"].id, _so_rov())
                tekshir("13) printer agenti yo'q — 422", "chiqdi", 422)
            except HTTPException as e:
                tekshir("13) printer agenti yo'q — 422", e.status_code, 422)
            agent.can_print = True
            await db.commit()
        finally:
            queue.pool = None

    # 14) stavka: mes_* yozilmagan = 0; hodimga alohida stavka (qayta-qayta MES ga kirmaganga chora)
    async with local_session() as db:
        bugun = date.today()
        jadval = await s.stavkalar(db)
        tekshir("14) mes_detal: yozilmagan = 0, oddiy detal = 500",
                (s.stavka(jadval, "kirmasdan", "mes_detal", bugun), s.stavka(jadval, "kirmasdan", "detal", bugun)),
                (Decimal(0), Decimal(500)))  # fmt: skip
        # fixture jurnali (haqiqiy plagin jurnali, xeshli) 2026-12-17 sanali; 9) dagi vedomost kechagi davrni
        # qotiradi — boshqa kuni yurgizilganda bu qator qotgan davrga tushmasin, u BUGUNGA ko'chiriladi
        # (sinov sanaga bog'liq emas)
        q0 = await db.get(MessizIsh, kirmasdan_id)
        assert q0 is not None
        q0.kun = bugun
        await db.commit()
        await s.stavka_qosh(db, "kirmasdan", "mes_detal", Decimal(1000), bugun, moliya_id, arrachi_id)
        await db.commit()
        q = await db.get(MessizIsh, kirmasdan_id)
        assert q is not None
        tekshir("14) shaxsiy stavka: arrachi kirmasdan qatori = 2 MES detal × 1000", q.summa, Decimal("2000.00"))
        jadval = await s.stavkalar(db)
        tekshir("14) stavka: arrachi / boshqa hodim / arrachi begona m² (umumiy)",
                (s.stavka(jadval, "kirmasdan", "mes_detal", bugun, arrachi_id),
                 s.stavka(jadval, "kirmasdan", "mes_detal", bugun, 1),
                 s.stavka(jadval, "begona", "m2", bugun, arrachi_id)),
                (Decimal(1000), Decimal(0), Decimal(10000)))  # fmt: skip
        try:
            await s.stavka_qosh(db, "kirmasdan", "mes_detal", Decimal(2000), bugun, moliya_id,
                                arrachi_id)  # fmt: skip
            tekshir("14) o'sha hodimga o'sha sana — rad", "yozildi", "rad")
        except s.MessizXato:
            await db.rollback()
            tekshir("14) o'sha hodimga o'sha sana — rad", "rad", "rad")
        await s.stavka_qosh(db, "kirmasdan", "mes_detal", Decimal(300), bugun, moliya_id, 1)
        await db.commit()
        q = await db.get(MessizIsh, kirmasdan_id)
        assert q is not None
        tekshir("14) boshqa hodimning stavkasi arrachiga tegmaydi", q.summa, Decimal("2000.00"))

    # 15) MES cheklari oldindan (sanasiz) — stanok MES siz ishlasa ham MES detaliga AYNAN MES cheki chiqadi
    async with local_session() as db:
        ol = await bridge_kdt_cheklar_oldindan(db, file="B-2 LDSP.xml", order="B-2", authorization=AUTH)
        kutilgan = list(
            (
                await db.execute(
                    select(PartInstance.qr_text)
                    .join(Part, Part.id == PartInstance.part_id)
                    .where(PartInstance.order_id == b2_id, PartInstance.label_printed_at.is_(None))
                    .order_by(Part.label_num, PartInstance.instance_no)
                )
            ).scalars()
        )
        tekshir("15) faqat chek chiqmagan nusxalar", [c.qr for c in ol.cheklar], kutilgan)
        sana = (ol.order_number, ol.sana.x, ol.sana.y, ol.sana.mm)
        tekshir("15) sana joyi = labels.SANA_JOYI", sana, ("B-2", *SANA_JOYI))
        if ol.cheklar:
            rasm = Image.open(io.BytesIO(base64.b64decode(ol.cheklar[0].png)))
            tekshir("15) PNG 80×60 mm (640×480, 1-bit)", (rasm.size, rasm.mode), ((640, 480), "1"))
            x, y, _m = SANA_JOYI
            joy = (int((x - 22) * 8), int(y * 8), int(x * 8) + 2, int((y + 3) * 8))
            oq = rasm.convert("L").crop(joy).getextrema() == (255, 255)
            inst = await db.scalar(select(PartInstance.id).where(PartInstance.qr_text == ol.cheklar[0].qr))
            data = await load_label_data(db, inst or 0)
            assert data is not None
            sanali = min(Image.open(io.BytesIO(render_label_png(data))).convert("L").crop(joy).getdata()) < 255
            tekshir("15) oldindan chek SANASIZ (oddiy MES chekida sana bor)", (oq, sanali), (True, True))
        try:
            await bridge_kdt_cheklar_oldindan(db, file="B-2 LDSP.xml", order="B-2", authorization="Bearer yolgon")
            tekshir("15) begona token — rad", "berildi", "rad")
        except HTTPException:
            tekshir("15) begona token — rad", "rad", "rad")
    # 15) stanok cheki (MXKDT) — MES maketi, MES buyurtmasi detali bo'lsa nomi MES dan; QR o'qiladi (CHEK_PNG)
    png = render_chek_png(
        ChekData(
            qr="MXKDT:9f1c2d3e4b5a69788796a5b4c3d2e1f0", seq=13, vaqt=datetime(2026, 12, 17, 12, 40), stanok="KDT-1",
            uzunlik=2780, eni=600, material="LDSP Kashmir shagrin", qalinlik=16, fayl="Sarvar oshxona.xml",
            buyurtma="B-2", label=115, mesniki=True, mes_siz=True, nom="Detal 115", loyiha="Shkaf", soni=2, nusxa_no=1,
            tekstura=True,
        )
    )  # fmt: skip
    rasm = Image.open(io.BytesIO(png))
    tekshir("15) stanok cheki MES maketida: 640×480, 1-bit", (rasm.size, rasm.mode), ((640, 480), "1"))
    CHEK_PNG.write_bytes(png)

    # 16) omborga qoldiq (egasi 2026-12-18): list tugaganda stanokda «QOLDIQ» cheki;
    #     MES omborida MX bo'lagi `kutish` → `ombor` (chek chiqishi bilan avtomatik)
    async with local_session() as db:
        b2o = await db.get(Order, b2_id)
        assert b2o is not None
        b2o.cutmap = {"materials": [{"sheets": [{"no": 1, "mx_op": "op1", "mx_index": 2, "mult": 2}]}]}
        db.add(KroyLoyiha(order_id=b2_id, project_id="P-sinov", number="1345"))
        umumiy: dict[str, Any] = {
            "material_nom": "LDSP Oq", "uzunlik": Decimal("1830"), "eni": Decimal("1084"), "qty": 0, "joy": KUTISH,
            "manba": "mx", "kirim_id": "IN-2026-0001", "mx_loyiha": "P-sinov", "mx_op": "op1", "manba_order_id": b2_id,
        }  # fmt: skip
        bolak = OmborBolak(barkod="MX-IN-2026-0001-1", qty_pending=2, jami=2, karta=2, nusxa=2, **umumiy)
        # boshqa kartadagi xuddi shu o'lchamli bo'lak — stanokdagi qoldiq unga TEGMASLIGI kerak
        boshqa = OmborBolak(barkod="MX-IN-2026-0001-2", qty_pending=1, jami=1, karta=5, nusxa=1, **umumiy)
        db.add_all([bolak, boshqa])
        await db.flush()
        atx = WasteItem(
            order_id=b2_id, material_name="LDSP Oq", sheet_no=1, length=1830, width=1084, qr_text="ATX-B-2-1"
        )
        db.add(atx)
        await db.flush()
        db.add(OmborBolakYorliq(bolak_id=bolak.id, waste_id=atx.id, qr="ATX-B-2-1"))
        await db.commit()
        bolak_id, boshqa_id = bolak.id, boshqa.id
    async with local_session() as db:
        ol = await bridge_kdt_cheklar_oldindan(db, file="B-2 LDSP.xml", order="B-2", authorization=AUTH)
    tekshir(
        "16) oldindan qoldiqlar: ATX yorlig'i + MX kodi (yorlig'i yetmagan dona), labellar — karta detallari",
        sorted((q.barkod, q.qr, q.uzunlik, q.eni, q.list_no, tuple(q.labellar)) for q in ol.qoldiqlar),
        sorted(
            [
                ("MX-IN-2026-0001-1", "ATX-B-2-1", 1830.0, 1084.0, 1, (114, 115, 116)),
                ("MX-IN-2026-0001-1", "", 1830.0, 1084.0, 1, (114, 115, 116)),
                ("MX-IN-2026-0001-2", "", 1830.0, 1084.0, 0, ()),
            ]
        ),
    )
    umum: dict[str, Any] = {
        "fayl": "B-2 LDSP.xml", "material": "LDSP Oq", "qalinlik": 16, "remnant_no": "7", "panel": 1, "list_no": 1,
        "loyiha": "Shkaf",
    }  # fmt: skip
    qoldiq = [
        # MES keshidagi ATX yorlig'i bilan chiqqan chek
        j.yoz("qoldiq", False, None, buyurtma="B-2", labellar=[114, 115], uzunlik=1830, eni=1084, chek="ATX-B-2-1",
              qr_manba="ATX", **umum),
        # MES bilan aloqa bo'lmagan: MXKDT QR, o'lcham burilgan — karta (detal 116) + o'lcham bo'yicha
        j.yoz("qoldiq", False, None, lokal_chek=True, buyurtma="B-2", labellar=[116], uzunlik=1084, eni=1830,
              qr_manba="MXKDT", **umum),
        # shu kartaning hamma donasi omborda — boshqa kartadagi bo'lakka o'tmaydi
        j.yoz("qoldiq", False, None, lokal_chek=True, buyurtma="B-2", labellar=[114], uzunlik=1830, eni=1084,
              qr_manba="MXKDT", **umum),
        # begona fayl (MES buyurtmasi emas)
        j.yoz("qoldiq", False, None, lokal_chek=True, buyurtma="", labellar=[], uzunlik=900, eni=400, qr_manba="MXKDT",
              **{**umum, "fayl": "Fleshka.xml"}),
    ]  # fmt: skip
    async with local_session() as db:
        r = await bridge_kdt_ish(db, KdtIshPush(yozuvlar=qoldiq), authorization=AUTH)
    tekshir("16) qoldiq yozuvlari qabul", (r.qabul, r.zanjir), (4, "ok"))
    async with local_session() as db:
        b1q = await db.get(OmborBolak, bolak_id)
        b2q = await db.get(OmborBolak, boshqa_id)
        assert b1q is not None and b2q is not None
        tekshir(
            "16) bo'lak omborga (2/2), boshqa karta tegilmadi",
            (b1q.joy, b1q.qty, b1q.qty_pending, b2q.joy, b2q.qty, b2q.qty_pending),
            (OMBOR, 2, 0, KUTISH, 0, 1),
        )
        yozuvlar = list(
            (
                await db.execute(select(KdtIshYozuv).where(KdtIshYozuv.tur == "qoldiq").order_by(KdtIshYozuv.seq))
            ).scalars()
        )
        tekshir(
            "16) natijalar",
            [y.natija for y in yozuvlar],
            [
                "qoldiq: MX-IN-2026-0001-1 omborga (kutishda 1)",
                "qoldiq: MX-IN-2026-0001-1 omborga (kutishda 0)",
                "qoldiq: MX-IN-2026-0001-1 allaqachon omborda",
                "qoldiq: buyurtma topilmadi (fayl MES buyurtmasi emas)",
            ],
        )
        tekshir("16) chek QR saqlandi (qidirish / qayta chiqarish uchun)", yozuvlar[0].chek, "ATX-B-2-1")
    async with local_session() as db:
        ol = await bridge_kdt_cheklar_oldindan(db, file="B-2 LDSP.xml", order="B-2", authorization=AUTH)
    tekshir("16) omborga o'tgandan keyin oldindan ro'yxatda faqat boshqa karta", [q.barkod for q in ol.qoldiqlar],
            ["MX-IN-2026-0001-2"])  # fmt: skip

    xato = [(n, o, k) for n, o, k in natija if o != k]
    for n, o, k in natija:
        print(("  OK  " if o == k else "  XATO") + f" {n}: {o!r}" + ("" if o == k else f" (kutilgan {k!r})"))
    print(f"\n{len(natija) - len(xato)}/{len(natija)} o'tdi" + (" — XATO BOR" if xato else ""))


if __name__ == "__main__":
    asyncio.run(main())
