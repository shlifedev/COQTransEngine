"""python3 tools/glue/check.py [text/glue] [--examples] [--sample 60]"""
import argparse
import collections
import json
import random
import re
from pathlib import Path

root = Path(__file__).resolve().parents[2]
word = r"[a-zA-Z_][a-zA-Z_0-9]*"
slot = re.compile(rf"=(?:{word}(?:'s|#)?|v:[A-Za-z'-]+|\[{word}\])=")
option = re.compile(rf"\[([^\[\]\n]+?):({word})\]")
markup = re.compile(r"\{\{[^{}|\n]*\||[&^][a-zA-Z]")

def check(s):
    # max=10의 등호는 원문의 일부다.
    rest = slot.sub("", s.replace("(max=10)", "(max 10)"))
    if not s.strip() or "=" in rest or re.search(r"[«»]|%[toOSTde]|\{\d+(?::[^}]*)?\}", rest):
        return "치환자"
    level = 0
    for token in re.findall(r"\{\{|\}\}", s):
        level += 1 if token == "{{" else -1
        if level < 0:
            return "색상"
    if level:
        return "색상"
    if re.search(r"\[[^\[\]]+:\s*\]|:opt\d+\b|\[[^\[\]]*:[a-zA-Z_][a-zA-Z_0-9]*$", option.sub("", s)):
        return "선택 부분"
    return None

def broad(s):
    if not slot.search(s):
        return False
    fixed = option.sub("", markup.sub("", s))
    words = re.findall("[A-Za-z]+", slot.sub(" ", fixed))
    verbs = re.findall("=v:([a-zA-Z'-]+)=", fixed)
    return len(words + verbs) < 2 or bool(re.search(r"=[a-z]\w*==[a-z]\w*=", s))

def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("dir", type=Path, nargs="?", default=root/"text/glue")
    cli.add_argument("--sample", type=int, default=0)
    cli.add_argument("--examples", action="store_true")
    args = cli.parse_args()
    rows, keys, pairs, resolved = [], set(), set(), set()
    errors = 0
    def read(name):
        for line in (args.dir / (name + ".jsonl")).read_text().splitlines():
            yield json.loads(line)
    for name in ("found","hand","hand2"):
        counts = collections.Counter()
        for row in read(name):
            k, en, at = row["k"], row["en"], row["at"]
            why = check(en)
            if k in keys or (en, at) in pairs:
                why = "중복"
            if at not in ("log","popup","desc","name","float","label") or not re.fullmatch(r"Glue#.+[.]cs:[^/]+/[1-9][0-9]*@"+at,k):
                why = "출력 위치"
            if not row["src"] or not all(re.fullmatch(r".+\.cs:\d+", s) for s in row["src"]):
                why = "출처"
            if why:
                print(why, k, en[:135])
                errors += 1
            keys.add(k)
            pairs.add((en, at))
            rows.append(row)
            if name!="found":
                resolved.update(row["src"])
            counts[at]+=1
        print(name, sum(counts.values()), dict(counts))
    # 새로 추출한 경우에만 원작 코드에서 따로 분류한 후보가 있다.
    for item in (read("manual") if (args.dir / "manual.jsonl").exists() else ()):
        if item["src"] not in resolved:
            errors+=1
            print("미처리", item["src"], item["reason"])
    warnings=[r for r in rows if broad(r["en"])]
    with (args.dir/"broad.jsonl").open("w") as out:
        for r in warnings:
            print(json.dumps({k:r[k] for k in ("at","en","k","src")},ensure_ascii=False),file=out)
    print("넓은 규칙", len(warnings), "old", sum("old" in r for r in rows))
    if args.examples:
        tests=(Path(__file__).with_name("examples.tsv")).read_text().splitlines()
        for test in tests:
            file, at, fragment=test.split("\t")
            if not any(at==r["at"] and fragment in r["en"] and any("/"+file+".cs:" in x for x in r["src"]) for r in rows):
                errors+=1
                print("누락",test)
        print("사례",len(tests))
    if args.sample:
        for r in random.Random(21233).sample(rows,args.sample):
            path, line=r["src"][0].rsplit(":",1)
            code = (root/"reference/code"/path).read_text().splitlines()
            print(r["k"],r["en"],path,line,code[int(line)-1].strip(),sep="\n")
    print("오류",errors)
    raise SystemExit(bool(errors))

if __name__=="__main__":
    main()
