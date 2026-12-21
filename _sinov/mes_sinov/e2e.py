# KDT plagini oqimi — sinov serveri (8020, mes_kdt_sinov bazasi) bilan
import json, uuid, datetime, httpx, redis
B = "http://127.0.0.1:8020/api/v1"
A = {"Authorization": "Bearer kdt-sinov-token"}
c = httpx.Client(timeout=30)
def k(tit, r):
    try: body = r.json()
    except Exception: body = r.text
    s = json.dumps(body, ensure_ascii=False)
    print(f"[{r.status_code}] {tit}: {s[:420]}")
    return body
k("crew (bo'sh)", c.get(B+"/bridge-agents/crew", headers=A))
h = k("helpers", c.get(B+"/bridge-agents/helpers", headers=A))
k("session (beyjik)", c.post(B+"/bridge-agents/session", headers=A, json={"badge_id": "3a9d4d9b-c4ab-425f-9adf-fddb0366bce6"}))
k("noto'g'ri parol", c.post(B+"/bridge-agents/session", headers=A, json={"username": "admin", "password": "xato"}))
k("helper 1-daraja", c.post(B+"/bridge-agents/session/helper", headers=A, json={"employee_id": 11, "rank": 1}))
cr = k("helper 2-daraja", c.post(B+"/bridge-agents/session/helper", headers=A, json={"employee_id": 12, "rank": 2}))
p = k("kdt-parts (order bilan)", c.get(B+"/bridge-agents/kdt-parts", headers=A, params={"file": "sinov ldsp.xml", "order": "B-2026-001"}))
qr = next((x["next_qr"] for x in p.get("parts", []) if x.get("next_qr")), None) if isinstance(p, dict) else None
print("next_qr =", qr)
if qr:
    k("scan + print_label", c.post(B+"/bridge-agents/scan", headers=A, json={"qr_text": qr, "client_event_id": uuid.uuid4().hex, "print_label": True}))
    rd = redis.Redis(port=6390); print("redis navbat kalitlari:", [x.decode() for x in rd.keys("*print*")])
    k("reprint chek_tugadi", c.post(B+"/bridge-agents/labels/reprint", headers=A, json={"qr_text": qr, "sabab": "chek_tugadi"}))
    k("reprint xato_kesildi (brak)", c.post(B+"/bridge-agents/labels/reprint", headers=A, json={"qr_text": qr, "sabab": "xato_kesildi", "izoh": "sinov"}))
now = datetime.datetime.now().astimezone().isoformat(timespec="seconds")
ev = uuid.uuid4().hex
k("kdt-stats", c.post(B+"/bridge-agents/kdt-stats", headers=A, json={"asosiy_m": 12.5, "podrezka_m": 12.5, "ish_soniya": 60, "holat": "processing", "client_event_id": ev, "vaqt": now}))
k("kdt-stats takror", c.post(B+"/bridge-agents/kdt-stats", headers=A, json={"asosiy_m": 12.5, "podrezka_m": 12.5, "ish_soniya": 60, "holat": "processing", "client_event_id": ev, "vaqt": now}))
k("andon", c.post(B+"/bridge-agents/andon", headers=A, json={"events": [{"type": "state", "session": "kdtsinov1", "seq": 1, "ts": int(datetime.datetime.now().timestamp()), "state": "PROCESSING"}], "current": {"state": "PROCESSING", "since": int(datetime.datetime.now().timestamp())}}))
k("saw-reset asosiy", c.post(B+"/bridge-agents/saw-reset", headers=A, json={"blade": "asosiy"}))
k("crew (sabab)", c.get(B+"/bridge-agents/crew", headers=A))
k("session/end -> E014 kutiladi", c.post(B+"/bridge-agents/session/end", headers=A, json={}))
t = c.post(B+"/login/access-token", data={"username": "admin", "password": "Sinov12345"})
print("admin login", t.status_code)
tok = t.json().get("access_token") if t.status_code == 200 else None
H = {"Authorization": f"Bearer {tok}"} if tok else {}
if not tok: H = {}; c.cookies.update(t.cookies)
pend = k("admin: pending", c.get(B+"/machines/arra-tig/pending", headers=H))
for x in (pend if isinstance(pend, list) else []):
    k("admin: confirm", c.post(B+f"/machines/arra-tig/{x['id']}/confirm", headers=H))
k("state", c.get(B+"/bridge-agents/kdt-stats/state", headers=A))
k("session/end (tasdiqdan keyin)", c.post(B+"/bridge-agents/session/end", headers=A, json={}))
