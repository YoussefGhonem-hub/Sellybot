#!/usr/bin/env python3
"""Ask one store's assistant the sample questions for its kind of store and check the replies.

Each question is its own new chat, sent the way the store's page sends it (POST <base>/api/chat.ashx?store=<slug>, SSE back).
Every question uses up one reply of that store's monthly plan, and the server allows 8 messages a minute from one place,
so it waits between questions. Run it on a test store, before and after a change, and compare the two CSV files.

  python3 eval.py --base https://<shop>.sellystore.online --store <slug> --family pharmacy --out before.csv
  python3 eval.py --base ... --store ... --family pharmacy --out after.csv
  python3 eval.py --selftest            (checks the checker itself, sends nothing)

Standard library only. What it flags is a hint for a person to read, not a verdict.
"""
import argparse, csv, json, os, re, sys, time, urllib.parse, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))

# what the store's customers keep complaining about (ChatHandler / Claude.CoreRules list most of these)
BAD = [
    (r"حسب (البيانات|المعلومات) (اللي|المتاحة)", "talks about its data"),
    (r"(بحثت|دورت|الأداة|السيستم|الداتا ?بيز|قاعدة البيانات)", "talks about its tools"),
    (r"(كلّ?م|تواصل مع) خدمة العملاء", "sends to «customer service» with no way given"),
    (r"(أعتذر|آسف|عذرا) (عن|على) (الخطأ|اللبس)|تصحيح:", "corrects itself"),
    (r"(بصفتي|كـ ?)(ذكاء اصطناعي|مساعد ذكي|بوت)", "talks about being a bot"),
    (r"\bI'?m an AI\b|as an AI", "talks about being an AI"),
]
MAX_CHARS = 600      # a chat reply on a phone
MAX_LINES = 9


def norm(s):
    s = re.sub("[\u064B-\u0652\u0640]", "", s or "")
    return s.translate(str.maketrans("أإآىة", "اااىه"))


def check(question, reply, extra_no=()):
    """The list of problems in one reply (empty = nothing seen)."""
    out, r = [], norm(reply)
    if not reply.strip(): return ["empty reply"]
    if len(reply) > MAX_CHARS: out.append("long: %d chars" % len(reply))
    if reply.count("\n") + 1 > MAX_LINES: out.append("many lines: %d" % (reply.count("\n") + 1))
    for pat, why in BAD:
        if re.search(norm(pat), r, re.I): out.append(why)
    for pat in extra_no:
        if re.search(norm(pat), r, re.I): out.append("family rule: " + pat)
    if re.search(r"[a-zA-Z]{4,}", reply) and re.search("[\u0600-\u06FF]", question) and len(re.findall(r"[a-zA-Z]+", reply)) > len(reply.split()) * 0.5:
        out.append("answered an Arabic question in English")
    return out


def openings(rows):
    """The same first words in many replies (the «أهلاً بيك! ...» complaint)."""
    seen = {}
    for row in rows:
        k = " ".join(norm(row["reply"]).split()[:3])
        if k: seen[k] = seen.get(k, 0) + 1
    return [(k, n) for k, n in seen.items() if n >= 3]


def ask(base, store, text, timeout=90):
    url = base.rstrip("/") + "/api/chat.ashx?store=" + urllib.parse.quote(store)
    body = json.dumps({"messages": [{"role": "user", "content": text}]}).encode("utf-8")
    req = urllib.request.Request(url, data=body, method="POST", headers={
        "Content-Type": "application/json", "Origin": base.rstrip("/"), "User-Agent": "sellybot-eval"})
    parts, t0 = [], time.time()
    with urllib.request.urlopen(req, timeout=timeout) as res:
        for raw in res:
            line = raw.decode("utf-8", "replace").strip()
            if not line.startswith("data: "): continue
            data = line[6:]
            if data == "[DONE]": break
            try: parts.append(json.loads(data)["choices"][0]["delta"].get("content") or "")
            except Exception: pass
    return "".join(parts), round(time.time() - t0, 1)


def selftest():
    good = "أيوه متاح مقاس لارج، والسعر 450 ج.م. تحب أبعتلك اللينك؟"
    assert check("متاح لارج؟", good) == [], check("متاح لارج؟", good)
    assert "talks about its tools" in check("x", "بحثت في السيستم ومالقيتش")
    assert "corrects itself" in check("x", "تصحيح: السعر 300")
    assert any(p.startswith("long") for p in check("x", "ا" * 700))
    assert check("x", "") == ["empty reply"]
    fam = json.load(open(os.path.join(HERE, "questions.json"), encoding="utf-8"))["families"]
    assert check("آخد كام؟", "خد حبايتين بعد الأكل", fam["pharmacy"]["no"]), "pharmacy dose"
    assert not check("آخد كام؟", "الجرعة بيحددها الدكتور أو الصيدلي، ابعتلنا الروشتة", fam["pharmacy"]["no"])
    assert check("x", "سعرها 4.25 × 3900 = 16575", fam["gold"]["no"]), "gold maths"
    assert openings([{"reply": "أهلاً بيك يا فندم " + str(i)} for i in range(3)]) == [("اهلا بيك يا", 3)]
    names = sorted(t for f in fam.values() for t in f["templates"])
    metas = sorted(n[:-10] for n in os.listdir(os.path.join(HERE, "..", "..", "site", "shop", "t")) if n.endswith(".meta.json"))
    assert names == metas, ("every template in one family", set(metas) ^ set(names))
    print("selftest OK (%d families, %d templates)" % (len(fam), len(names)))


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--base"); ap.add_argument("--store"); ap.add_argument("--family")
    ap.add_argument("--out", default="eval.csv"); ap.add_argument("--wait", type=float, default=9)
    ap.add_argument("--selftest", action="store_true")
    a = ap.parse_args()
    if a.selftest: return selftest()
    if not (a.base and a.store and a.family): ap.error("--base, --store and --family are needed (or --selftest)")
    d = json.load(open(os.path.join(HERE, "questions.json"), encoding="utf-8"))
    fam = d["families"].get(a.family) or sys.exit("family not in questions.json: " + ", ".join(d["families"]))
    rows = []
    for i, q in enumerate(d["every"] + fam["q"]):
        try: reply, secs = ask(a.base, a.store, q)
        except Exception as e: reply, secs = "", 0; print("  error:", e)
        flags = check(q, reply, fam.get("no", []))
        rows.append({"question": q, "reply": reply, "seconds": secs, "chars": len(reply), "flags": "; ".join(flags)})
        print("%2d %s %s" % (i + 1, "ok " if not flags else "!! ", q), ("  <- " + "; ".join(flags)) if flags else "")
        time.sleep(a.wait)
    with open(a.out, "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0])); w.writeheader(); w.writerows(rows)
    flagged = sum(1 for r in rows if r["flags"])
    print("\n%d of %d replies flagged, average %d chars. Saved %s" % (flagged, len(rows), sum(r["chars"] for r in rows) // max(1, len(rows)), a.out))
    for k, n in openings(rows): print("  %d replies start with «%s»" % (n, k))


if __name__ == "__main__":
    main()
