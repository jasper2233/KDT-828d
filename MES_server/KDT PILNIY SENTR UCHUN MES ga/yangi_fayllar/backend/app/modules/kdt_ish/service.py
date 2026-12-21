"""KDT pilniy sentr plagini jurnalini qabul qilish va MES siz ish hisobi (egasining qarori 2026-12-17).

Oqim (`POST /bridge-agents/kdt-ish`, `routes.py`):
1. `qabul_qil` — zanjir tekshiruvi, yozuvlarni saqlash va turiga qarab tarqatish:
   `stat` -> `arra_tig.kdt_stat` (tig' hisobi, `/kdt-stats` bilan bir xil), `holat` -> `andon_event` (OYY),
   `list`/`detal`/`mes_kirish` -> MES siz ish (`MessizIsh`). Bitta yozuvning xatosi butun partiyani
   yiqitmaydi (savepoint): plagin 200 olmaguncha navbatini qayta yuboradi — «zaharli» yozuv uni abadiy to'sardi.
2. `belgila` — MES siz kesilgan MES buyurtmasi detallarini «kesildi» qiladi (haqsiz skan). Faqat arrachining
   aktiv smenasi bo'lsa; har skan alohida commit (`finalize_scan` o'zi commit qiladi).
Hisob-kitob (`ushlanmaga`, `tolangan`) — tannarx vedomosti va kassa uchun.
"""

import hashlib
import json
import logging
import re
from collections import defaultdict
from collections.abc import Awaitable, Callable
from dataclasses import dataclass, field
from datetime import UTC, date, datetime, timedelta
from decimal import ROUND_HALF_UP, Decimal
from typing import Any

from pydantic import ValidationError
from sqlalchemy import and_, exists, func, or_, select, update
from sqlalchemy.dialects.postgresql import insert as pg_insert
from sqlalchemy.ext.asyncio import AsyncSession

from app.core.config import TASHKENT_TZ
from app.core.utils.rate_limit import rate_limiter
from app.core.ws import ws_manager
from app.models import AndonEvent, Employee, Machine, Order, Part, PartInstance, Post, Scan, WasteItem
from app.models.enums import OrderStatus
from app.modules.integratsiya.models import KroyLoyiha
from app.modules.kassa.models import KassaOrder
from app.modules.kdt_ish.models import (
    CHEK_PREFIKS,
    MESSIZ_BIRLIKLAR,
    MESSIZ_NOL_BIRLIKLAR,
    KdtHaqsizSkan,
    KdtIshYozuv,
    KdtZanjir,
    MessizIsh,
    MessizStavka,
    MessizTolov,
)
from app.modules.ombor.models.bolak import KUTISH, OMBOR, OmborBolak, OmborBolakYorliq
from app.modules.tannarx.models import IshHaqiUshlanma, IshHaqiVedomost
from app.schemas.bridge_agents import AndonEventIn
from app.services import arra_tig
from app.services.activity import touch_activity
from app.services.andon import save_live
from app.services.scanning import (
    ScanRejected,
    active_session,
    crew_sessions,
    finalize_scan,
    log_rejected_scan,
    record_scan_at,
)

log = logging.getLogger(__name__)

_0 = Decimal(0)
_Q = Decimal("0.01")
_XESH_RE = re.compile(r"^[0-9a-f]{32}$")
_ID_RE = re.compile(r"^[0-9A-Za-z_-]{1,32}$")
#: Plagin soati noto'g'ri bo'lsa kelajak vaqti yozilmasin (`/andon`, `/kdt-stats` bilan bir xil)
_SOAT_FARQI = timedelta(minutes=5)
#: Shundan yangi yozuv kelsa — arrachi stanok yonida ishlayapti (harakatsizlik avto-yopishiga qarshi)
_FAOL_OYNA = timedelta(minutes=10)
#: Andon jonli holati yangilanadigan oyna (TTL 90 s, plagin statistikasi har 60 s)
_JONLI_OYNA = timedelta(minutes=3)
_FAYL_MAX = 50
_BELGILASH_MAX = 50
#: KDT plagini `holat` maydoni -> andon holati
_STAT_HOLAT = {"processing": "PROCESSING", "alarm": "FAULT", "ready": "IDLE"}


def xesh(oldingi: str, m: str) -> str:
    """Plagin `Hisob.cs` dagi bilan AYNAN bir xil: sha256(oldingi + "|" + m), hex, birinchi 32 belgi."""
    return hashlib.sha256(f"{oldingi}|{m}".encode()).hexdigest()[:32]


def kun_of(t: datetime) -> date:
    return t.astimezone(TASHKENT_TZ).date()


def _vaqt(qiymat: Any, now: datetime) -> datetime:
    try:
        t = datetime.fromisoformat(str(qiymat))
    except ValueError:
        return now
    if t.tzinfo is None:
        t = t.replace(tzinfo=TASHKENT_TZ)
    return now if t > now + _SOAT_FARQI else t


def _int(x: Any) -> int | None:
    try:
        return int(x) if x is not None and not isinstance(x, bool) else None
    except (TypeError, ValueError):
        return None


def _son(x: Any) -> float:
    try:
        v = float(x)
    except (TypeError, ValueError):
        return 0.0
    return v if v == v and abs(v) < 1e9 else 0.0  # NaN/cheksiz -> 0


def _dec(x: float, q: str = "0.001") -> Decimal:
    return Decimal(str(x)).quantize(Decimal(q), ROUND_HALF_UP)


@dataclass
class QabulNatija:
    qabul: int = 0
    takror: int = 0
    buzuq: int = 0
    uzilishlar: int = 0
    oxirgi_seq: int = 0
    #: `kdt_stat` tig'ni yopdi — WS xabari commit'dan keyin
    bloklandi: bool = False
    #: Shu partiyada arrachi kirdi (MES siz davr yopildi)
    kirish: bool = False
    #: Arrachi stanok yonida (yangi ish yozuvi) — faollik yangilansin
    faol: bool = False
    jonli: bool = False
    xatolar: list[str] = field(default_factory=list)


# ───────────────────────── qabul ─────────────────────────
async def zanjir(db: AsyncSession, machine_id: int) -> KdtZanjir:
    """Stanok zanjiri — qator QULFI bilan: bitta stanokdan parallel kelgan partiyalar navbat bilan o'tadi."""
    await db.execute(
        pg_insert(KdtZanjir)
        .values(machine_id=machine_id, oxirgi_seq=0, oxirgi_xesh="", uzilishlar=0, is_deleted=False)
        .on_conflict_do_nothing(index_elements=["machine_id"])
    )
    return (
        await db.execute(select(KdtZanjir).where(KdtZanjir.machine_id == machine_id).with_for_update())
    ).scalar_one()


def _tahlil(raw: Any) -> tuple[int, str, str, dict[str, Any], str, str]:
    if not isinstance(raw, dict):
        raise ValueError
    m, h = raw.get("m"), raw.get("h")
    if not isinstance(m, str) or not isinstance(h, str) or not _XESH_RE.match(h):
        raise ValueError
    # NUL belgini Postgres na matnda, na JSONB da qabul qiladi (`/andon` dagi sabab)
    if "\x00" in m or "\\u0000" in m:
        raise ValueError
    y = json.loads(m)
    if not isinstance(y, dict):
        raise ValueError
    yid, seq, tur = str(y.get("id") or ""), _int(y.get("seq")), str(y.get("tur") or "")
    if not _ID_RE.match(yid) or seq is None or seq < 0 or not 0 < len(tur) <= 20:
        raise ValueError
    return seq, yid, tur, y, m, h


async def qabul_qil(
    db: AsyncSession, machine: Machine, agent_id: int | None, qatorlar: list[Any]
) -> tuple[QabulNatija, KdtZanjir]:
    """Jurnal partiyasini saqlaydi va tarqatadi. Commit — chaqiruvchida."""
    now = datetime.now(UTC)
    n = QabulNatija()
    z = await zanjir(db, machine.id)
    tahlil = []
    for raw in qatorlar:
        try:
            tahlil.append(_tahlil(raw))
        except (ValueError, TypeError):
            n.buzuq += 1
    tahlil.sort(key=lambda t: t[0])
    bor = set(
        (
            await db.execute(
                select(KdtIshYozuv.yozuv_id).where(
                    KdtIshYozuv.machine_id == machine.id, KdtIshYozuv.yozuv_id.in_([t[1] for t in tahlil])
                )
            )
        ).scalars()
    )
    yangi: list[KdtIshYozuv] = []
    for seq, yid, tur, y, m, h in tahlil:
        if yid in bor:
            n.takror += 1
            continue
        bor.add(yid)
        oldingi = str(y.get("oldingi") or "")
        sabab = None
        if xesh(oldingi, m) != h:
            sabab = f"[{seq}] xesh mos emas — yozuv stanokda tahrirlangan"
        elif z.oxirgi_seq == 0 and not z.oxirgi_xesh:
            pass  # shu stanokdan birinchi qabul — zanjir shu yerdan boshlanadi
        elif oldingi != z.oxirgi_xesh or seq != z.oxirgi_seq + 1:
            sabab = f"zanjir uzildi: kutilgan [{z.oxirgi_seq + 1}], kelgan [{seq}]" + (
                " — stanokdagi jurnal yangidan boshlangan (o'chirilgan?)"
                if seq <= z.oxirgi_seq
                else f" — {seq - z.oxirgi_seq - 1} yozuv yo'q (o'chirilgan?)"
                if seq > z.oxirgi_seq + 1
                else " — oldingi xesh mos emas"
            )
        if sabab is not None:
            z.uzilishlar += 1
            z.oxirgi_uzilish_at, z.oxirgi_uzilish = now, sabab[:300]
            n.uzilishlar += 1
        z.oxirgi_seq, z.oxirgi_xesh = seq, h
        yoz = KdtIshYozuv(
            machine_id=machine.id,
            agent_id=agent_id,
            yozuv_id=yid,
            seq=seq,
            vaqt=_vaqt(y.get("vaqt"), now),
            tur=tur,
            mes=y.get("mes") is True,
            arrachi_id=_int(y.get("arrachi_id")),
            xesh=h,
            oldingi=oldingi[:32],
            zanjir_ok=sabab is None,
            malumot=y,
            chek=(str(y.get("chek") or "").strip()[:120] or None) if tur in ("detal", "qoldiq") else None,
        )
        db.add(yoz)
        yangi.append(yoz)
    z.oxirgi_qabul_at = now
    n.qabul, n.oxirgi_seq = len(yangi), z.oxirgi_seq
    await db.flush()

    tegilgan: set[int] = set()
    machine_id = machine.id
    for yoz in yangi:
        pk, tur, seq = yoz.id, yoz.tur, yoz.seq
        stanok = await db.get(Machine, machine_id)  # savepoint rollback'idan keyin ham yuklangan bo'lsin
        assert stanok is not None
        try:
            async with db.begin_nested():
                await _tarqat(db, stanok, agent_id, yoz, n, tegilgan, now)
        except Exception as e:  # noqa: BLE001 — bitta yozuv butun partiyani (va plagin navbatini) to'smasin
            log.exception("kdt-ish: %s [%s] tarqatilmadi", tur, seq)
            await db.execute(update(KdtIshYozuv).where(KdtIshYozuv.id == pk).values(natija=f"xato: {e}"[:300]))
            n.xatolar.append(f"[{seq}] {tur}: {e}"[:200])
    for q in (await db.execute(select(MessizIsh).where(MessizIsh.id.in_(tegilgan)))).scalars():
        await narxla(db, q)
    await db.flush()
    return n, z


async def _tarqat(
    db: AsyncSession,
    machine: Machine,
    agent_id: int | None,
    yoz: KdtIshYozuv,
    n: QabulNatija,
    tegilgan: set[int],
    now: datetime,
) -> None:
    y = yoz.malumot
    yangi = yoz.vaqt >= now - _FAOL_OYNA
    if yoz.tur == "stat":
        asosiy, podrezka, ish = _son(y.get("asosiy_m")), _son(y.get("podrezka_m")), int(_son(y.get("ish_soniya")))
        if min(asosiy, podrezka, ish) < 0 or max(asosiy, podrezka) > 100_000 or ish > 86_400:
            yoz.natija = "stat: qiymat chegaradan tashqari — hisobga olinmadi"
            return
        holat = str(y.get("holat") or "")
        _qabul, blok = await arra_tig.kdt_stat(
            db,
            machine,
            agent_id=agent_id,
            client_event_id=yoz.yozuv_id,
            happened_at=yoz.vaqt,
            asosiy_m=_dec(asosiy, "0.01"),
            podrezka_m=_dec(podrezka, "0.01"),
            ish_soniya=ish,
            kesish_soniya=None,
            holat=holat if holat in _STAT_HOLAT else None,
        )
        n.bloklandi |= blok
        n.faol |= yoz.mes and yangi and ish > 0
        n.jonli |= yoz.mes and yoz.vaqt >= now - _JONLI_OYNA
    elif yoz.tur == "holat":
        try:
            ev = AndonEventIn.model_validate(y.get("andon"))
        except ValidationError:
            yoz.natija = "holat: andon hodisasi buzuq"
            return
        if ev.type != "state":
            yoz.natija = "holat: faqat state hodisasi qabul qilinadi"
            return
        at = (
            datetime.fromtimestamp(ev.ts, UTC)
            if 0 < ev.ts and datetime.fromtimestamp(ev.ts, UTC) <= now + _SOAT_FARQI
            else yoz.vaqt
        )
        await db.execute(
            pg_insert(AndonEvent)
            .values(
                machine_id=machine.id,
                agent_id=agent_id,
                session=ev.session,
                seq=ev.seq,
                kind=ev.type,
                state=ev.state,
                prev_state=ev.prev_state,
                prev_duration_s=ev.prev_duration_s,
                happened_at=at,
                payload={**ev.model_dump(), "manba": "kdt_plagin", "mes": yoz.mes},
                is_deleted=False,
            )
            .on_conflict_do_nothing(index_elements=["machine_id", "session", "seq"])
        )
        n.jonli |= yoz.mes and yoz.vaqt >= now - _JONLI_OYNA
    elif yoz.tur in ("list", "detal", "mes_kirish"):
        await _messiz(db, machine, yoz, n, tegilgan)
        n.faol |= yoz.mes and yangi and yoz.tur != "mes_kirish"
    elif yoz.tur == "qoldiq":
        await _qoldiq(db, yoz)
    # list_tugadi, mes_chiqish, plaginsiz_kesim — faqat saqlanadi (hisobot va tekshiruv uchun)


# ───────────────────────── omborga qoldiq (egasi 2026-12-18) ─────────────────────────
#: Stanokdagi (KDT) va MX bo'lagi o'lchami farqi chegarasi, mm
_QOLDIQ_MM = 2.0


async def _buyurtma_loyihasi(db: AsyncSession, raqam: str) -> tuple[Order | None, KroyLoyiha | None]:
    if not raqam:
        return None, None
    order = (
        await db.execute(select(Order).where(Order.number == raqam, Order.is_deleted == False))  # noqa: E712
    ).scalar_one_or_none()
    if order is None:
        return None, None
    link = (await db.execute(select(KroyLoyiha).where(KroyLoyiha.order_id == order.id))).scalar_one_or_none()
    return order, link


def _kartalar(order: Order) -> dict[tuple[str, int], list[int]]:
    """MX kartasi (`mx_op`, `mx_index`) → `order.cutmap` dagi list andozalari (`no`)."""
    out: dict[tuple[str, int], list[int]] = defaultdict(list)
    for mat in (order.cutmap or {}).get("materials", []):
        for sh in mat.get("sheets", []):
            no, op, idx = _int(sh.get("no")), sh.get("mx_op"), _int(sh.get("mx_index"))
            if no is not None and op and idx is not None:
                out[(str(op), idx)].append(no)
    return out


async def _andoza_labellari(db: AsyncSession, order_id: int, andozalar: list[int]) -> dict[int, set[int]]:
    """List andozasi (`pattern_no`) → undagi detallar `Part.label_num` (plagin listni shu bilan taniydi)."""
    out: dict[int, set[int]] = defaultdict(set)
    if not andozalar:
        return out
    for pat, label in (
        await db.execute(
            select(PartInstance.pattern_no, Part.label_num)
            .join(Part, Part.id == PartInstance.part_id)
            .where(
                PartInstance.order_id == order_id,
                PartInstance.pattern_no.in_(andozalar),
                PartInstance.is_deleted == False,  # noqa: E712
                Part.label_num.is_not(None),
            )
            .distinct()
        )
    ).tuples():
        if pat is not None and label is not None:
            out[pat].add(label)
    return out


async def oldindan_qoldiqlar(db: AsyncSession, raqam: str) -> list[dict[str, Any]]:
    """KDT plaginiga (`kdt-cheklar-oldindan`): shu buyurtmaning omborga kutilayotgan MX bo'laklari.

    List tugaganda stanokda chiqadigan qoldiq chekining QR'i uchun:
    - har chek chiqmagan ATX yorlig'i (`OmborBolakYorliq`) — alohida qator (bitta jismoniy bo'lak);
    - yorlig'i yetmagan dona — MX shtrix-kodi bilan bitta qator.
    `labellar` — shu bo'lak kartasidagi detallar `label_num` i (plagin listni shu bilan taniydi).
    """
    order, link = await _buyurtma_loyihasi(db, raqam)
    if order is None or link is None:
        return []
    bolaklar = list(
        (
            await db.execute(
                select(OmborBolak)
                .where(
                    OmborBolak.mx_loyiha == link.project_id,
                    OmborBolak.manba == "mx",
                    OmborBolak.joy.in_((KUTISH, OMBOR)),
                    OmborBolak.qty_pending > 0,
                    OmborBolak.is_deleted == False,  # noqa: E712
                )
                .order_by(OmborBolak.id)
            )
        ).scalars()
    )
    if not bolaklar:
        return []
    yorliqlar: dict[int, list[tuple[str, int]]] = defaultdict(list)
    for bid, qr, sheet_no in (
        await db.execute(
            select(OmborBolakYorliq.bolak_id, OmborBolakYorliq.qr, WasteItem.sheet_no)
            .join(WasteItem, WasteItem.id == OmborBolakYorliq.waste_id)
            .where(
                OmborBolakYorliq.bolak_id.in_([b.id for b in bolaklar]),
                WasteItem.is_deleted == False,  # noqa: E712
                WasteItem.label_printed_at.is_(None),
            )
            .order_by(OmborBolakYorliq.id)
        )
    ).tuples():
        yorliqlar[bid].append((qr, sheet_no))
    kartalar = _kartalar(order)
    lab = await _andoza_labellari(db, order.id, sorted({no for nos in kartalar.values() for no in nos}))
    out: list[dict[str, Any]] = []
    for b in bolaklar:
        nos = kartalar.get((b.mx_op or "", b.karta), []) if b.karta is not None else []
        labellar = sorted({x for no in nos for x in lab.get(no, set())})[:60]
        asos = {
            "barkod": b.barkod,
            "uzunlik": float(b.uzunlik),
            "eni": float(b.eni),
            "material": b.material_nom,
            "loyiha": order.project_name or "",
            "labellar": labellar,
        }
        ys = yorliqlar.get(b.id, [])[: b.qty_pending]
        out += [{**asos, "qr": qr, "list_no": sheet_no} for qr, sheet_no in ys]
        if len(ys) < b.qty_pending:
            out.append({**asos, "qr": "", "list_no": min(nos) if nos else 0})
    return out


async def _qoldiq(db: AsyncSession, yoz: KdtIshYozuv) -> None:
    """Stanokda omborga qoladigan qoldiq kesildi: MES dagi MX bo'lagining bitta donasi `kutish` → `ombor`.

    Plagin `qoldiq` yozuvi list tugaganda keladi, chek stanokda chiqqan (egasi: chek chiqishi bilan avtomatik omborda).
    Bo'lak: chekdagi QR (ATX yorlig'i yoki MX shtrix-kodi), bo'lmasa buyurtma + shu listdagi detallar kartasi + o'lcham
    (±2 mm). ARRA skanlaridan `map.done` allaqachon o'tkazgan bo'lsa — qayta o'tkazilmaydi; boshqa kartadagi xuddi shu
    o'lchamli bo'lakka tegilmaydi.
    """
    y = yoz.malumot
    raqam = str(y.get("buyurtma") or "").strip()
    a, b = _son(y.get("uzunlik")), _son(y.get("eni"))
    dl, dw = max(a, b), min(a, b)
    qr = str(y.get("chek") or "").strip()
    order, link = await _buyurtma_loyihasi(db, raqam)
    if order is None:
        yoz.natija = "qoldiq: buyurtma topilmadi" + (f" ({raqam})" if raqam else " (fayl MES buyurtmasi emas)")
        return
    if link is None:
        yoz.natija = f"qoldiq: {raqam} MX Kroy loyihasiga bog'lanmagan — ombor kirimi yo'q"
        return
    bolaklar = list(
        (
            await db.execute(
                select(OmborBolak)
                .where(
                    OmborBolak.mx_loyiha == link.project_id,
                    OmborBolak.manba == "mx",
                    OmborBolak.joy.in_((KUTISH, OMBOR)),
                    OmborBolak.is_deleted == False,  # noqa: E712
                )
                .order_by(OmborBolak.id)
                .with_for_update()
            )
        ).scalars()
    )
    tanlov: OmborBolak | None = None
    if qr:
        bid = (
            await db.execute(select(OmborBolakYorliq.bolak_id).where(OmborBolakYorliq.qr == qr))
        ).scalar_one_or_none()
        tanlov = next((x for x in bolaklar if x.id == bid or x.barkod == qr), None)
    if tanlov is None:
        mos = [x for x in bolaklar if abs(float(x.uzunlik) - dl) <= _QOLDIQ_MM and abs(float(x.eni) - dw) <= _QOLDIQ_MM]
        labellar = {v for v in (_int(x) for x in (y.get("labellar") or [])) if v}
        if labellar:
            kartalar = _kartalar(order)
            lab = await _andoza_labellari(db, order.id, sorted({no for nos in kartalar.values() for no in nos}))
            bu = {k for k, nos in kartalar.items() if any(labellar & lab.get(no, set()) for no in nos)}
            if bu:
                mos = [x for x in mos if x.karta is not None and (x.mx_op or "", x.karta) in bu]
        tanlov = next((x for x in mos if x.qty_pending > 0), mos[0] if mos else None)
    if tanlov is None:
        yoz.natija = f"qoldiq: {raqam} da {dl:g}x{dw:g} kutilayotgan MX bo'lagi topilmadi"
        return
    if tanlov.qty_pending <= 0:
        yoz.natija = f"qoldiq: {tanlov.barkod} allaqachon omborda"
        return
    tanlov.qty_pending -= 1
    tanlov.qty += 1
    tanlov.joy = OMBOR
    yoz.natija = f"qoldiq: {tanlov.barkod} omborga (kutishda {tanlov.qty_pending})"


# ───────────────────────── MES siz ish ─────────────────────────
async def _hodim(db: AsyncSession, employee_id: int | None) -> Employee | None:
    if employee_id is None:
        return None
    e = await db.get(Employee, employee_id)
    return e if e is not None and not e.is_deleted else None


async def _ochiq_kirmasdan(db: AsyncSession, machine_id: int, vaqt: datetime, yarat: bool) -> MessizIsh | None:
    q = (
        await db.execute(
            select(MessizIsh)
            .where(
                MessizIsh.machine_id == machine_id,
                MessizIsh.turi == "kirmasdan",
                MessizIsh.yopilgan_at.is_(None),
                MessizIsh.qotirilgan_at.is_(None),
                MessizIsh.is_deleted == False,  # noqa: E712
            )
            .order_by(MessizIsh.id)
            .limit(1)
            .with_for_update()
        )
    ).scalar_one_or_none()
    if q is None and yarat:
        q = MessizIsh(machine_id=machine_id, turi="kirmasdan", kun=kun_of(vaqt), dan=vaqt, gacha=vaqt)
        db.add(q)
        await db.flush()
    return q


async def _begona(db: AsyncSession, machine_id: int, employee_id: int, vaqt: datetime) -> MessizIsh:
    kun = kun_of(vaqt)
    q = (
        await db.execute(
            select(MessizIsh)
            .where(
                MessizIsh.machine_id == machine_id,
                MessizIsh.turi == "begona",
                MessizIsh.employee_id == employee_id,
                MessizIsh.kun == kun,
                MessizIsh.qotirilgan_at.is_(None),
                MessizIsh.is_deleted == False,  # noqa: E712
            )
            .order_by(MessizIsh.id)
            .limit(1)
            .with_for_update()
        )
    ).scalar_one_or_none()
    if q is None:
        q = MessizIsh(machine_id=machine_id, turi="begona", employee_id=employee_id, kun=kun, dan=vaqt, gacha=vaqt)
        db.add(q)
        await db.flush()
    return q


def _mesniki(y: dict[str, Any]) -> bool:
    """Detal MES buyurtmasidanmi: plagin XML dagi `mebelix_label` / `mebelix_order` dan aniqlaydi."""
    return (_int(y.get("label")) or 0) > 0 or bool(str(y.get("buyurtma") or "").strip())


async def _messiz(db: AsyncSession, machine: Machine, yoz: KdtIshYozuv, n: QabulNatija, tegilgan: set[int]) -> None:
    y = yoz.malumot
    if yoz.tur == "mes_kirish":
        davr = await _ochiq_kirmasdan(db, machine.id, yoz.vaqt, yarat=False)
        n.kirish = True
        if davr is None:
            return
        emp = await _hodim(db, yoz.arrachi_id)
        if emp is None:
            yoz.natija = f"mes_kirish: arrachi {yoz.arrachi_id} topilmadi — MES siz ish egasiz qoldi"
            return
        davr.employee_id, davr.yopilgan_at, davr.kun = emp.id, yoz.vaqt, kun_of(yoz.vaqt)
        davr.kirish_yozuv_id = yoz.yozuv_id
        yoz.natija = f"MES siz ish #{davr.id} shu arrachiga yozildi"
        tegilgan.add(davr.id)
        return

    mesniki = _mesniki(y) if yoz.tur == "detal" else y.get("mes_fayl") is True
    q: MessizIsh | None
    if not yoz.mes:
        q = await _ochiq_kirmasdan(db, machine.id, yoz.vaqt, yarat=True)
    elif not mesniki:
        emp = await _hodim(db, yoz.arrachi_id)
        if emp is None:
            yoz.natija = f"begona fayl: arrachi {yoz.arrachi_id} topilmadi"
            return
        q = await _begona(db, machine.id, emp.id, yoz.vaqt)
    else:
        return  # MES ga kirib, MES fayli — oddiy ish (skan plagindan)
    assert q is not None
    if yoz.tur == "detal":
        m2 = _dec(_son(y.get("uzunlik")) * _son(y.get("eni")) / 1e6)
        if mesniki:
            q.mes_detal_soni += 1
            q.mes_m2 += m2
        else:
            q.detal_soni += 1
            q.m2 += m2
    elif mesniki:
        q.mes_list_soni += 1
    else:
        q.list_soni += 1
    q.dan, q.gacha = min(q.dan, yoz.vaqt), max(q.gacha, yoz.vaqt)
    if q.turi == "kirmasdan":
        q.kun = kun_of(q.gacha)
    fayl = str(y.get("fayl") or "")[:120]
    if fayl and fayl not in q.fayllar and len(q.fayllar) < _FAYL_MAX:
        q.fayllar = [*q.fayllar, fayl]
    tegilgan.add(q.id)


def hajmlar(q: MessizIsh) -> dict[str, Decimal]:
    return {
        "m2": q.m2,
        "detal": Decimal(q.detal_soni),
        "list": Decimal(q.list_soni),
        "mes_m2": q.mes_m2,
        "mes_detal": Decimal(q.mes_detal_soni),
        "mes_list": Decimal(q.mes_list_soni),
    }


#: (turi, birlik, employee_id | None) -> [(amal_boshi, narx), ...] sana tartibida
Jadval = dict[tuple[str, str, int | None], list[tuple[date, Decimal]]]


async def stavkalar(db: AsyncSession) -> Jadval:
    out: Jadval = defaultdict(list)
    for s in (
        await db.execute(
            select(MessizStavka).where(MessizStavka.is_deleted == False).order_by(MessizStavka.amal_boshi)  # noqa: E712
        )
    ).scalars():
        out[(s.turi, s.birlik, s.employee_id)].append((s.amal_boshi, s.narx))
    return out


def stavka(jadval: Jadval, turi: str, birlik: str, d: date, employee_id: int | None = None) -> Decimal | None:
    """Arrachining o'z stavkasi (chora) umumiydan ustun. `mes_*` birliklarida stavka yo'q bo'lsa 0 — egasining
    qarori (2026-12-17): MES siz kesilgan MES detallari uchun ushlanmaydi, stavka faqat chora uchun qo'yiladi."""
    kalitlar = (
        [(turi, birlik, employee_id), (turi, birlik, None)] if employee_id is not None else [(turi, birlik, None)]
    )
    for kalit in kalitlar:
        tarix = [nx for a, nx in jadval.get(kalit, []) if a <= d]
        if tarix:
            return tarix[-1]
    return _0 if birlik in MESSIZ_NOL_BIRLIKLAR else None


async def narxla(db: AsyncSession, q: MessizIsh) -> None:
    """Summa — MES stavkasi bo'yicha (qotirilgan qator o'zgarmaydi)."""
    if q.qotirilgan_at is not None:
        return
    jadval = await stavkalar(db)
    summa, stavkasiz = _0, False
    for birlik, hajm in hajmlar(q).items():
        if hajm <= 0:
            continue
        narx = stavka(jadval, q.turi, birlik, q.kun, q.employee_id)
        if narx is None:
            stavkasiz = True
        else:
            summa += hajm * narx
    q.summa, q.stavkasiz = summa.quantize(_Q, ROUND_HALF_UP), stavkasiz


async def stavka_qosh(
    db: AsyncSession,
    turi: str,
    birlik: str,
    narx: Decimal,
    amal_boshi: date,
    user_id: int | None,
    employee_id: int | None = None,
) -> MessizStavka:
    """`employee_id` — faqat shu arrachiga (qayta-qayta MES ga kirmay ishlaganga chora), aks holda hammaga."""
    xato = []
    if birlik not in MESSIZ_BIRLIKLAR:
        xato.append(f"Noma'lum birlik: {birlik}")
    if employee_id is not None:
        emp = await db.get(Employee, employee_id)
        if emp is None or emp.is_deleted:
            xato.append("Hodim topilmadi")
    band = await db.scalar(
        select(IshHaqiVedomost.no).where(IshHaqiVedomost.holat == "tasdiqlangan", IshHaqiVedomost.gacha >= amal_boshi)
    )
    if band:
        xato.append(f"{amal_boshi} dan keyingi davr {band} da tasdiqlangan — stavka keyingi sanadan o'zgaradi")
    if await db.scalar(
        select(MessizStavka.id).where(
            MessizStavka.turi == turi,
            MessizStavka.birlik == birlik,
            MessizStavka.amal_boshi == amal_boshi,
            MessizStavka.employee_id.is_(None) if employee_id is None else MessizStavka.employee_id == employee_id,
            MessizStavka.is_deleted == False,  # noqa: E712
        )
    ):
        xato.append(f"{amal_boshi} dan bu stavka allaqachon yozilgan")
    if xato:
        raise MessizXato(xato)
    s = MessizStavka(
        turi=turi, birlik=birlik, narx=narx, amal_boshi=amal_boshi, employee_id=employee_id, yozgan_id=user_id
    )
    db.add(s)
    await db.flush()
    # Hali qotmagan qatorlar yangi stavka bilan qayta baholanadi
    shart = [
        MessizIsh.turi == turi,
        MessizIsh.qotirilgan_at.is_(None),
        MessizIsh.kun >= amal_boshi,
        MessizIsh.is_deleted == False,  # noqa: E712
    ]
    if employee_id is not None:
        shart.append(MessizIsh.employee_id == employee_id)
    for q in (await db.execute(select(MessizIsh).where(*shart))).scalars():
        await narxla(db, q)
    await db.flush()
    return s


class MessizXato(Exception):
    def __init__(self, xatolar: list[str]) -> None:
        super().__init__(" · ".join(xatolar))
        self.xatolar = xatolar


# ───────────────────────── to'lov va ushlanma ─────────────────────────
async def tolangan(db: AsyncSession, ids: list[int]) -> dict[int, Decimal]:
    """Kassaga to'langan (storno ayirilgan) summa — kassa jurnalidan, saqlanmaydi."""
    if not ids:
        return {}
    bog: dict[int, int] = dict(
        (
            await db.execute(
                select(MessizTolov.kassa_order_id, MessizTolov.messiz_ish_id).where(MessizTolov.messiz_ish_id.in_(ids))
            )
        )
        .tuples()
        .all()
    )
    out: dict[int, Decimal] = defaultdict(lambda: _0)
    if not bog:
        return out
    for oid, storno_of, summa in (
        await db.execute(
            select(KassaOrder.id, KassaOrder.storno_of_id, KassaOrder.summa).where(
                or_(KassaOrder.id.in_(list(bog)), KassaOrder.storno_of_id.in_(list(bog)))
            )
        )
    ).all():
        asl = storno_of if storno_of is not None else oid
        out[bog[asl]] += summa
    return out


def _vedomostda() -> Any:
    """MES siz ish bekor qilinmagan vedomostga (qoralama yoki tasdiqlangan) kirganmi."""
    return exists(
        select(IshHaqiUshlanma.id)
        .join(IshHaqiVedomost, IshHaqiVedomost.id == IshHaqiUshlanma.vedomost_id)
        .where(IshHaqiUshlanma.messiz_ish_id == MessizIsh.id, IshHaqiVedomost.holat != "bekor")
    )


SCHYOT_KALIT = "messiz"


async def schyot(db: AsyncSession) -> str | None:
    """Buxgalter tasdiqlagan MES siz ish schyoti (Buxgalteriya → Qoidalar, kalit `messiz`): ish haqidan ushlanma
    (D 6710 — K shu) va kassaga to'lov (D kassa — K shu). Yo'q bo'lsa pul harakati yo'q — summa hodim qarzi."""
    from app.modules.buxgalteriya.models import BuxQoida  # buxgalteriya kdt_ish ni bilmaydi

    kod: str | None = await db.scalar(select(BuxQoida.schyot).where(BuxQoida.kalit == SCHYOT_KALIT))
    return kod


@dataclass
class HodimQarzi:
    employee_id: int
    ishlar: int = 0
    kirmasdan: int = 0
    begona: int = 0
    mes_detal: int = 0
    detal: int = 0
    oxirgi_kun: date | None = None
    summa: Decimal = _0
    tolangan: Decimal = _0
    ushlangan: Decimal = _0
    kechirilgan: Decimal = _0
    qoldiq: Decimal = _0


async def hodim_qarzlari(db: AsyncSession, employee_id: int | None = None) -> list[HodimQarzi]:
    """Hodim bo'yicha MES siz ish (egasi: «aynan qaysi hodim qilgan bo'lsa shuning jadvalida turadi»).

    `kirmasdan` — MES ga kirmay ishlagan davrlar soni: qayta-qayta buzganga chora (shaxsiy stavka) uchun.
    `qoldiq` — hali to'lanmagan va ushlanmagan summa (kechirilgani hisobga olinmaydi)."""
    q = select(MessizIsh).where(MessizIsh.is_deleted == False, MessizIsh.employee_id.is_not(None))  # noqa: E712
    if employee_id is not None:
        q = q.where(MessizIsh.employee_id == employee_id)
    rows = list((await db.execute(q)).scalars())
    ids = [r.id for r in rows]
    toldi = await tolangan(db, ids)
    ushlandi: dict[int, Decimal] = defaultdict(lambda: _0)
    if ids:
        for mi, summa in (
            await db.execute(
                select(IshHaqiUshlanma.messiz_ish_id, IshHaqiUshlanma.summa)
                .join(IshHaqiVedomost, IshHaqiVedomost.id == IshHaqiUshlanma.vedomost_id)
                .where(IshHaqiUshlanma.messiz_ish_id.in_(ids), IshHaqiVedomost.holat == "tasdiqlangan")
            )
        ).tuples():
            if mi is not None:
                ushlandi[mi] += summa
    out: dict[int, HodimQarzi] = {}
    for r in rows:
        assert r.employee_id is not None
        h = out.setdefault(r.employee_id, HodimQarzi(r.employee_id))
        h.ishlar += 1
        h.kirmasdan += r.turi == "kirmasdan"
        h.begona += r.turi == "begona"
        h.mes_detal += r.mes_detal_soni
        h.detal += r.detal_soni
        h.oxirgi_kun = r.kun if h.oxirgi_kun is None else max(h.oxirgi_kun, r.kun)
        h.summa += r.summa
        t, u = toldi.get(r.id, _0), ushlandi.get(r.id, _0)
        h.tolangan += t
        h.ushlangan += u
        if r.kechirildi_at is not None:
            h.kechirilgan += r.summa
        else:
            h.qoldiq += max(_0, r.summa - t - u)
    return sorted(out.values(), key=lambda h: (-h.qoldiq, -h.kirmasdan, h.employee_id))


@dataclass
class Ushlanma:
    messiz_ish_id: int
    employee_id: int
    summa: Decimal


async def ushlanmaga(db: AsyncSession, gacha: date, vedomost_id: int | None = None) -> tuple[list[Ushlanma], list[str]]:
    """`gacha` kunigacha bo'lgan, egasi bor, kechirilmagan, to'liq to'lanmagan va hali vedomostga kirmagan MES siz
    ishlar — ish haqidan ushlanadi (`vedomost_id` berilsa — o'sha vedomostdagilari ham, tasdiqlashdagi qayta tekshiruv).
    Ikkinchi qiymat — vedomostni to'xtatadigan xatolar (stavkasi yo'q).

    Buxgalter MES siz ish schyotini (`BuxQoida` `messiz`) hali tasdiqlamagan bo'lsa — HECH NARSA ushlanmaydi:
    egasining qarori (2026-12-17) bilan summa shu paytgacha xatoni qilgan hodimning bo'ynida (qarz jadvalida) turadi."""
    if await schyot(db) is None:
        return [], []
    shart = and_(
        MessizIsh.is_deleted == False,  # noqa: E712
        MessizIsh.employee_id.is_not(None),
        MessizIsh.kechirildi_at.is_(None),
        MessizIsh.kun <= gacha,
        or_(MessizIsh.turi == "begona", MessizIsh.yopilgan_at.is_not(None)),
    )
    ichida = ~_vedomostda()
    if vedomost_id is not None:
        ichida = or_(
            ichida,
            exists(
                select(IshHaqiUshlanma.id).where(
                    IshHaqiUshlanma.messiz_ish_id == MessizIsh.id, IshHaqiUshlanma.vedomost_id == vedomost_id
                )
            ),
        )
    qatorlar = list((await db.execute(select(MessizIsh).where(shart, ichida).order_by(MessizIsh.id))).scalars())
    toldi = await tolangan(db, [q.id for q in qatorlar])
    out, xato = [], []
    stavkasiz = [q for q in qatorlar if q.stavkasiz]
    if stavkasiz:
        xato.append(f"MES siz ish stavkasi yo'q: {len(stavkasiz)} ta yozuv (Tannarx → MES siz ish stavkalari)")
    for q in qatorlar:
        qoldiq = q.summa - toldi.get(q.id, _0)
        if qoldiq > 0 and q.employee_id is not None:
            out.append(Ushlanma(q.id, q.employee_id, qoldiq.quantize(_Q, ROUND_HALF_UP)))
    return out, xato


async def qotir(db: AsyncSession, vedomost_id: int) -> None:
    """Vedomost tasdiqlandi — undagi MES siz ishlar qotadi (keyingi yozuvlar yangi qatorga tushadi)."""
    now = datetime.now(UTC)
    for q in (
        await db.execute(
            select(MessizIsh).where(
                MessizIsh.id.in_(
                    select(IshHaqiUshlanma.messiz_ish_id).where(
                        IshHaqiUshlanma.vedomost_id == vedomost_id, IshHaqiUshlanma.messiz_ish_id.is_not(None)
                    )
                )
            )
        )
    ).scalars():
        q.qotirilgan_at = now


# ───────────────────────── harakatsizlik va jonli holat ─────────────────────────
async def faollik(db: AsyncSession, machine_id: int) -> None:
    """Stanok ishlayapti — brigadaning harakatsizlik soati yangilanadi (`tasks.close_idle_sessions`).
    Plaginning davriy `GET /crew` so'rovi ATAYLAB faollik emas; bu — haqiqiy kesim (list/detal/ish vaqti)."""
    for s in await crew_sessions(db, machine_id):
        if s.user_id is not None:
            await touch_activity(rate_limiter.client, s.user_id)


async def jonli(db: AsyncSession, machine_id: int, agent_id: int | None) -> None:
    """Andon jonli holati (TTL 90 s) — oxirgi `state` hodisasidan; plagin statistikasi har daqiqada yangilaydi."""
    ev = (
        await db.execute(
            select(AndonEvent)
            .where(AndonEvent.machine_id == machine_id, AndonEvent.kind == "state", AndonEvent.is_deleted == False)  # noqa: E712
            .order_by(AndonEvent.happened_at.desc(), AndonEvent.id.desc())
            .limit(1)
        )
    ).scalar_one_or_none()
    if ev is None or ev.state is None:
        return
    since = int(ev.happened_at.timestamp())
    live = {
        "state": ev.state,
        "since": since,
        "lamps": None,
        "part_count": None,
        "agent_id": agent_id,
        "updated_at": int(datetime.now(UTC).timestamp()),
    }
    if await save_live(machine_id, live):
        await ws_manager.publish(
            "andon.state",
            {"machine_id": machine_id, "state": ev.state, "since": since, "lamps": None},
            machine_id=machine_id,
        )


# ───────────────────────── MES siz kesilgan MES detallari -> «kesildi» ─────────────────────────
async def belgila(db: AsyncSession, machine_id: int, agent_id: int | None, agent_name: str) -> int:
    """Arrachi kirgach: MES siz kesilgan MES buyurtmasi detallari uchun HAQSIZ skan (egasi: «ha, shunday belgilansin»).

    Skan arrachining aktiv smenasiga yoziladi (progress, keyingi post uni ko'radi), lekin `KdtHaqsizSkan` orqali
    ish haqiga kirmaydi — bu ish `MessizIsh` da baholangan. Chek CHIQARILMAYDI (detal allaqachon stanokdan
    ketgan bo'lishi mumkin) — kerak bo'lsa arrachi plagindagi «Chekni qayta chiqarish» bilan chiqaradi.
    Har detal alohida commit: `finalize_scan` va `log_rejected_scan` o'zlari commit/rollback qiladi — shuning uchun
    yozuvlar oldindan oddiy qiymatlarga olinadi va natija `UPDATE` bilan yoziladi (rollback obyektlarni eskirtiradi)."""
    machine = await db.get(Machine, machine_id)
    if machine is None:
        return 0
    try:
        await active_session(db, machine)
    except ScanRejected:
        return 0  # arrachi yo'q — keyingi partiyada
    navbat = [
        (yid, dict(m), vaqt)
        for yid, m, vaqt in (
            await db.execute(
                select(KdtIshYozuv.yozuv_id, KdtIshYozuv.malumot, KdtIshYozuv.vaqt)
                .where(
                    KdtIshYozuv.machine_id == machine_id,
                    KdtIshYozuv.tur == "detal",
                    KdtIshYozuv.mes == False,  # noqa: E712
                    KdtIshYozuv.natija.is_(None),
                )
                .order_by(KdtIshYozuv.seq)
                .limit(_BELGILASH_MAX)
            )
        ).all()
    ]

    async def natija(yid: str, matn: str) -> None:
        await db.execute(
            update(KdtIshYozuv)
            .where(KdtIshYozuv.machine_id == machine_id, KdtIshYozuv.yozuv_id == yid)
            .values(natija=matn[:300])
        )

    soni = 0
    for yid, y, kesilgan_at in navbat:
        try:
            natija_bor = await _belgila_bitta(db, machine_id, agent_id, agent_name, yid, y, kesilgan_at, natija)
        except Exception as exc:  # noqa: BLE001 — bitta «zaharli» yozuv keyingilarini abadiy to'smasin
            log.exception("kdt_ish.belgila: yozuv %s", yid)
            await db.rollback()
            await natija(yid, f"xato: {type(exc).__name__}")
            await db.commit()
            continue
        if natija_bor is None:
            break
        soni += natija_bor
    await db.commit()
    return soni


async def _belgila_bitta(
    db: AsyncSession,
    machine_id: int,
    agent_id: int | None,
    agent_name: str,
    yid: str,
    y: dict[str, Any],
    kesilgan_at: datetime,
    natija: Callable[[str, str], Awaitable[None]],
) -> int | None:
    """Bitta yozuv: 1 — belgilandi, 0 — natija yozildi (belgilanmadi), None — stanok/post yo'q (to'xtash)."""
    machine = await db.get(Machine, machine_id)  # rollback'dan keyin qayta yuklanadi
    post = await db.get(Post, machine.post_id) if machine is not None else None
    if machine is None or post is None:
        return None
    label, buyurtma = _int(y.get("label")) or 0, str(y.get("buyurtma") or "").strip()
    if not _mesniki(y):
        await natija(yid, "begona fayl detali — MES buyurtmasi emas")
        return 0
    if label <= 0 or not buyurtma:
        await natija(yid, "MES detali, lekin label yoki buyurtma raqami yo'q — belgilanmadi")
        return 0
    order_id = await db.scalar(
        select(Order.id).where(
            Order.number == buyurtma,
            Order.is_deleted == False,  # noqa: E712
            Order.status != OrderStatus.CANCELLED,
        )
    )
    part_id = (
        await db.scalar(
            select(Part.id)
            .where(Part.order_id == order_id, Part.label_num == label, Part.is_deleted == False)  # noqa: E712
            .order_by(Part.id)
            .limit(1)
        )
        if order_id is not None
        else None
    )
    if part_id is None:
        await natija(yid, f"«{buyurtma}» buyurtmasida {label}-detal topilmadi")
        return 0
    # Plagin MES ochiq paytda saqlagan nusxalar ro'yxatidan chekni stanokning o'zida chiqargan bo'lsa — AYNAN o'sha
    # nusxa (yorliqdagi QR keyingi postlarda skanlanadi); aks holda ARRA dan o'tmagan birinchi nusxa
    chek = str(y.get("chek") or "").strip()
    lokal_chek = False
    qr: str | None = None
    if chek and not chek.startswith(CHEK_PREFIKS):
        nusxa = (
            await db.execute(
                select(PartInstance.id, PartInstance.part_id).where(
                    PartInstance.qr_text == chek,
                    PartInstance.is_deleted == False,  # noqa: E712
                )
            )
        ).first()
        if nusxa is not None and nusxa.part_id == part_id:
            if await db.scalar(
                select(Scan.id)
                .where(
                    Scan.instance_id == nusxa.id,
                    Scan.post_id == post.id,
                    Scan.is_cancelled == False,  # noqa: E712
                    Scan.is_deleted == False,  # noqa: E712
                )
                .limit(1)
            ):
                await natija(yid, f"{chek}: stanokdagi chekdagi nusxa ARRA dan allaqachon o'tgan")
                return 0
            qr, lokal_chek = chek, True
    if qr is None:
        qr = await db.scalar(
            select(PartInstance.qr_text)
            .where(
                PartInstance.part_id == part_id,
                PartInstance.is_deleted == False,  # noqa: E712
                ~exists(
                    select(Scan.id).where(
                        Scan.instance_id == PartInstance.id,
                        Scan.post_id == post.id,
                        Scan.is_cancelled == False,  # noqa: E712
                        Scan.is_deleted == False,  # noqa: E712
                    )
                ),
            )
            .order_by(PartInstance.instance_no)
            .limit(1)
        )
    if qr is None:
        await natija(yid, f"{buyurtma} {label}-detal: hamma nusxa ARRA dan allaqachon o'tgan")
        return 0
    await db.commit()  # oldingi natijalar saqlansin — rad etilgan skan rollback qiladi
    try:
        session = await active_session(db, machine)
        outcome = await record_scan_at(
            db,
            machine=machine,
            post=post,
            session=session,
            qr_text=qr,
            client_event_id=f"kdt-{yid}",
            from_agent=True,
        )
    except ScanRejected as exc:
        await log_rejected_scan(db, exc, qr, source=f" (KDT, MES siz kesilgan, {agent_name})")
        await natija(yid, f"rad: {exc.code} {exc.message}")
        await db.commit()
        return 0
    if not outcome.duplicate:
        db.add(KdtHaqsizSkan(scan_id=outcome.scan.id, machine_id=machine_id, yozuv_id=yid, kesilgan_at=kesilgan_at))
    if lokal_chek:  # yorliq stanokda chiqqan — MES uni qayta chiqarmasin
        await db.execute(
            update(PartInstance)
            .where(PartInstance.qr_text == qr, PartInstance.label_printed_at.is_(None))
            .values(label_printed_at=kesilgan_at, label_post_id=post.id)
        )
    if lokal_chek:
        izoh = " — chek stanokda chiqqan"
    elif chek.startswith(CHEK_PREFIKS):
        izoh = " — stanokdagi chekda MES QR yo'q: MES chekini chiqarib yopishtiring"
    else:
        izoh = ""
    await natija(yid, f"belgilandi (haqsiz skan): {qr}{izoh}")
    await finalize_scan(db, outcome, source=f" (KDT, MES siz kesilgan — haqsiz, {agent_name})", agent_id=agent_id)
    return 1


async def holat_xulosa(db: AsyncSession, ids: list[int]) -> dict[int, str]:
    """`egasiz` | `ochiq` (hodim qarzi) | `vedomostda` | `ushlandi` | `tolangan` | `ushlanmaydi` (summa 0) |
    `kechirildi` — ro'yxat uchun."""
    if not ids:
        return {}
    toldi = await tolangan(db, ids)
    ved: dict[int | None, str] = dict(
        (
            await db.execute(
                select(IshHaqiUshlanma.messiz_ish_id, IshHaqiVedomost.holat)
                .join(IshHaqiVedomost, IshHaqiVedomost.id == IshHaqiUshlanma.vedomost_id)
                .where(IshHaqiUshlanma.messiz_ish_id.in_(ids), IshHaqiVedomost.holat != "bekor")
            )
        )
        .tuples()
        .all()
    )
    out: dict[int, str] = {}
    for q in (await db.execute(select(MessizIsh).where(MessizIsh.id.in_(ids)))).scalars():
        if q.kechirildi_at is not None:
            out[q.id] = "kechirildi"
        elif ved.get(q.id) == "tasdiqlangan":
            out[q.id] = "ushlandi"
        elif q.summa > 0 and toldi.get(q.id, _0) >= q.summa:
            out[q.id] = "tolangan"
        elif q.summa == 0 and not q.stavkasiz and q.employee_id is not None:
            out[q.id] = "ushlanmaydi"  # faqat MES detallari (stavka 0) — egasi: ushlanmaydi
        elif ved.get(q.id) == "qoralama":
            out[q.id] = "vedomostda"
        elif q.employee_id is None:
            out[q.id] = "egasiz"
        else:
            out[q.id] = "ochiq"
    return out


async def oxirgi_yozuv_vaqti(db: AsyncSession, machine_id: int) -> datetime | None:
    vaqt: datetime | None = await db.scalar(
        select(func.max(KdtIshYozuv.vaqt)).where(KdtIshYozuv.machine_id == machine_id)
    )
    return vaqt
