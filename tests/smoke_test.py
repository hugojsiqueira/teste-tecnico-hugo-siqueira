"""Testes de integração. Execute apenas em um ambiente de desenvolvimento/teste."""
import concurrent.futures
import datetime as dt
import json
import os
import urllib.error
import urllib.parse
import urllib.request
import uuid
from zoneinfo import ZoneInfo

BASE = os.getenv("API_BASE_URL", "http://localhost:5080").rstrip("/")
API = "/api"
DEALER = "11111111-1111-4111-8111-111111111111"
OTHER = "22222222-2222-4222-8222-222222222222"


def request(method, path, body=None):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(
        BASE + API + path, data=data, method=method,
        headers={"Content-Type": "application/json"},
    )
    try:
        with urllib.request.urlopen(req, timeout=45) as response:
            raw = response.read()
            return response.status, json.loads(raw) if raw else None
    except urllib.error.HTTPError as exc:
        raw = exc.read()
        return exc.code, json.loads(raw) if raw else None


def expect(method, path, wanted, body=None, code=None):
    actual, result = request(method, path, body)
    assert actual == wanted, (method, path, wanted, actual, result)
    if code is not None:
        assert result.get("code") == code, result
    return result


def main():
    expect("GET", "/health", 200)
    dealers = expect("GET", "/dealerships", 200)
    policy = next(d for d in dealers if d["id"] == DEALER)
    tz = ZoneInfo(policy["timeZoneId"])
    now = dt.datetime.now(tz)
    day = now.date() + dt.timedelta(days=2)
    while day.weekday() == 6:  # unidade Centro fecha aos domingos
        day += dt.timedelta(days=1)
    start = dt.datetime.combine(day, dt.time(10))
    def iso(value):
        return value.isoformat(timespec="seconds")

    def vehicle(available=True):
        payload = {"dealershipId": DEALER, "brand": "Toyota", "model": "Teste",
                   "year": 2025, "code": "TEST-" + uuid.uuid4().hex[:12], "isAvailable": available}
        result = expect("POST", "/vehicles", 201, payload)
        return result, payload

    v, payload = vehicle()
    expect("POST", "/vehicles", 409, payload, "duplicate_vehicle_code")
    expect("GET", "/vehicles/" + v["id"], 200)
    unavailable, unavailable_payload = vehicle(False)
    valid = {"dealershipId": DEALER, "vehicleId": v["id"], "customerName": " Cliente Teste ",
             "phone": "(91) 99999-9999", "email": " CLIENTE@EXAMPLE.COM ",
             "startLocal": iso(start), "durationMinutes": 30}

    expect("POST", "/appointments", 400, {**valid, "phone": None, "email": None}, "contact_required")
    expect("POST", "/appointments", 400, {**valid, "durationMinutes": 1}, "invalid_duration")
    expect("POST", "/appointments", 400, {**valid, "startLocal": iso(start.replace(hour=7))}, "outside_business_hours")
    expect("POST", "/appointments", 400, {**valid, "startLocal": iso(start + dt.timedelta(days=31))}, "maximum_advance")
    expect("POST", "/appointments", 400, {**valid, "startLocal": iso(now.replace(tzinfo=None) - dt.timedelta(hours=1))}, "minimum_notice")
    expect("POST", "/appointments", 400, {**valid, "dealershipId": OTHER}, "vehicle_wrong_dealership")
    expect("POST", "/appointments", 409, {**valid, "vehicleId": unavailable["id"]}, "vehicle_unavailable")
    expect("PUT", "/vehicles/" + unavailable["id"], 200, {**unavailable_payload, "isAvailable": True})

    appointment = expect("POST", "/appointments", 201, valid)
    assert appointment["customerName"] == "Cliente Teste"
    assert appointment["phone"] == "91999999999"
    assert appointment["email"] == "cliente@example.com"
    assert appointment["status"] == "Scheduled"
    expect("GET", "/appointments/" + appointment["id"], 200)
    expect("POST", "/appointments", 409, valid, "schedule_conflict")
    expect("POST", "/appointments", 409, {**valid, "startLocal": iso(start + dt.timedelta(minutes=30))}, "schedule_conflict")
    boundary = expect("POST", "/appointments", 201, {**valid, "startLocal": iso(start + dt.timedelta(minutes=45))})
    assert boundary["id"] != appointment["id"]

    query = urllib.parse.urlencode({"dealershipId": DEALER, "vehicleId": v["id"], "from": day.isoformat(), "to": day.isoformat(), "status": "Scheduled"})
    listing = expect("GET", "/appointments?" + query, 200)
    assert {a["id"] for a in listing} == {appointment["id"], boundary["id"]}, listing
    expect("GET", "/appointments?" + urllib.parse.urlencode({
        "dealershipId": DEALER, "from": (day + dt.timedelta(days=1)).isoformat(),
        "to": day.isoformat()}), 400, code="invalid_period")

    route = "/appointments/" + appointment["id"] + "/cancel"
    expect("POST", route, 400, {"reason": ""})
    cancelled = expect("POST", route, 200, {"reason": " Mudança de agenda "})
    assert cancelled["status"] == "Cancelled" and cancelled["cancelledAt"]
    assert cancelled["cancellationReason"] == "Mudança de agenda"
    expect("POST", route, 409, {"reason": "Repetição"}, "invalid_transition")
    expect("POST", "/appointments", 201, valid)
    history = expect("GET", "/appointments?" + urllib.parse.urlencode({
        "dealershipId": DEALER, "vehicleId": v["id"], "status": "Cancelled"}), 200)
    assert any(a["id"] == appointment["id"] for a in history)

    race_vehicle, _ = vehicle()
    race_payload = {**valid, "vehicleId": race_vehicle["id"]}
    with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
        results = list(pool.map(lambda _: request("POST", "/appointments", race_payload), range(2)))
    assert sorted(status for status, _ in results) == [201, 409], results
    assert next(body for status, body in results if status == 409)["code"] == "schedule_conflict"
    print("PASS: Oracle, criação, filtros, validação, conflitos, preparação, cancelamento e concorrência.")


if __name__ == "__main__":
    main()
