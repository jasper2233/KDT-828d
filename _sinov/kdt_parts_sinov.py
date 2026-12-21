import asyncio, sys
from datetime import datetime, UTC
from types import SimpleNamespace as N
from unittest.mock import patch
import app.main  # noqa
from app.api.routes import bridge_agents as ba

def order(i, nom, t):
    return N(id=i, number=f"B-2026-{i:03}", project_name=nom, project_loaded_at=t, created_at=t)
ORD = [order(1, "4502 Mirkomil", datetime(2026,12,1,tzinfo=UTC)), order(2, "4502", datetime(2026,12,10,tzinfo=UTC)),
       order(3, "3241 Akmal Soqoq", datetime(2026,12,2,tzinfo=UTC))]
def part(i, oid, ln, mat, txt, cnt): return N(id=i, order_id=oid, label_num=ln, material_name=mat, txt=txt, count=cnt, code=f"01_{i:03}", name=f"detal{i}", length=565.0, width=415.0, thickness=18.0)
PARTS = [part(10,1,9,"ldsp astana tekistura",True,2), part(11,1,10,"ldsp astana tekistura",True,2), part(12,1,1,"ldsp oq",False,1),
         part(20,3,1,"XDF oq",False,1)]
INST = [N(part_id=10, instance_no=1, qr_text="B-2026-001_100701_01_010_1", label_printed_at=datetime.now(UTC)),
        N(part_id=10, instance_no=2, qr_text="B-2026-001_100701_01_010_2", label_printed_at=None),
        N(part_id=11, instance_no=1, qr_text="B-2026-001_100701_01_011_1", label_printed_at=None)]
class R:
    def __init__(s, v): s.v=v
    def scalars(s): return iter(s.v)
    def scalar_one_or_none(s): return s.v[0] if s.v else None
class DB:
    async def execute(s, q):
        t = str(q)
        if "FROM \"order\"" in t:
            pr = q.compile().params
            if "number_1" in pr: return R([o for o in ORD if o.number == pr["number_1"]])
            return R(ORD)
        if "FROM part_instance" in t: return R(INST)
        oid = q.compile().params.get("order_id_1")
        return R([p for p in PARTS if p.order_id == oid])
async def agent(db, a): return N(id=1)
async def main():
    with patch.object(ba, "_agent_by_token", agent):
        for f in [r"E:\Workstation\4502_Mirkomil\4502 Mirkomil ldsp astana tekistura.xml", "4502_Mirkomil_ldsp_astana_tekistura.xml",
                  "3241 Akmal Soqoq XDF 2800x2070 mm 5.8 kv.xml", "9999 Nomalum.xml"]:
            try:
                r = await ba.bridge_kdt_parts(DB(), f)
                print(f"{f}\n  -> {r.order_number} '{r.project_name}' material='{r.material}' matched={r.material_matched}")
                for p in r.parts: print(f"     print_code={p.print_code} texture={p.texture} next_qr={p.next_qr} nusxa={[(i.instance_no,i.printed) for i in p.instances]}")
            except Exception as e: print(f"{f}\n  -> {type(e).__name__}: {e}")
async def main2():
    with patch.object(ba, "_agent_by_token", agent):
        for f, o in [("Мирзабек ldsp astana tekistura.xml", "B-2026-001"), ("x.xml", "B-2026-777")]:
            try:
                r = await ba.bridge_kdt_parts(DB(), f, o)
                print(f, o, "->", r.order_number, "material=", repr(r.material), [p.print_code for p in r.parts])
            except Exception as e: print(f, o, "->", type(e).__name__, e)
asyncio.run(main()); asyncio.run(main2())
