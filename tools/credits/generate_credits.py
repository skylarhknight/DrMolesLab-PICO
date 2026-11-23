#!/usr/bin/env python3
"""F18: writes the in-app credits file from docs/SOURCES.xml.

Lists every chemistry source (S/C ids) that the shipped content or runtime code cites, with its title and URL,
next to the fixed software and font credits. Run from the repository root after changing content or sources:

    python3 tools/credits/generate_credits.py

CreditsTests fails when a cited source is missing from the generated file.
"""
import json
import pathlib
import re
import xml.etree.ElementTree as ET

ROOT = pathlib.Path(__file__).resolve().parents[2]
CONTENT = ROOT / "Assets/DrMole/Content/Resources/DrMoleContent"
OUT = CONTENT / "credits.json"
ID = re.compile(r"\b([SC]\d{2,3})\b")

SOFTWARE = [
    {"name": "Unity engine and Unity packages (Universal Render Pipeline, XR Interaction Toolkit, XR Hands, OpenXR Plugin, "
             "XR Plug-in Management, Input System, TextMeshPro)", "by": "Unity Technologies",
     "license": "Unity Terms of Service and Unity Companion License"},
    {"name": "PICO Unity Integration SDK", "by": "PICO Technology Co., Ltd.", "license": "Proprietary; used under PICO's developer terms",
     "target": "pico"},
    {"name": "Meta XR Core SDK", "by": "Meta Platforms, Inc.", "license": "Oculus SDK License Agreement", "target": "quest"},
    {"name": "Liberation Sans font", "by": "Red Hat, Inc.", "license": "SIL Open Font License 1.1"},
    {"name": "Noto Sans SC font (Simplified Chinese subset)", "by": "Google and Adobe (Noto CJK)", "license": "SIL Open Font License 1.1"},
    {"name": "Background music generated for Dr. Mole's Lab with ElevenLabs Music v2.5 (via Higgsfield)", "by": "ElevenLabs",
     "license": "Generated output; prompts and terms in ArtSource/Audio/Music/manifest.json"},
]


def cited_ids():
    ids = set()
    for path in CONTENT.glob("*.json"):
        if path.name != OUT.name:
            ids.update(ID.findall(path.read_text(encoding="utf-8")))
    for path in (ROOT / "Assets/DrMole").rglob("*.cs"):
        if "/Tests/" not in str(path):
            ids.update(ID.findall(path.read_text(encoding="utf-8")))
    return ids


def main():
    sources = {s.get("id"): s for s in ET.parse(ROOT / "docs/SOURCES.xml").getroot().iter("source")}
    entries = []
    for source_id in sorted(cited_ids(), key=lambda s: (s[0], int(s[1:]))):
        source = sources.get(source_id)
        if source is None:
            continue
        entries.append({"id": source_id, "title": source.findtext("title", "").strip(), "url": source.get("url", "")})
    data = {
        "schemaVersion": 1,
        "art": "Original models, sound effects and icons made for Dr. Mole's Lab (sources in ArtSource/); generated music listed below.",
        "software": SOFTWARE,
        "sources": entries,
    }
    OUT.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"wrote {OUT.relative_to(ROOT)}: {len(entries)} sources")


if __name__ == "__main__":
    main()
