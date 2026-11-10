#!/usr/bin/env python3
"""Validate and package the 62 laboratory design images and recorded approval states. Standard library only.

Run from any directory: python3 /path/to/Inputs/v01/build_review_pack.py
Exit 2 means incomplete/invalid inputs; no finished catalog or ZIP is written.
This checks file integrity and coverage, not art approval, mesh quality, or VR performance.
"""

from __future__ import annotations

import csv
import hashlib
import html
import json
from pathlib import Path
import shutil
import struct
import sys
from urllib.parse import quote
import zipfile
import zlib


PACK = Path(__file__).resolve().parent
EXPECTED_IMAGES = 62
EXPECTED_NEW_SOURCES = 49
PENDING = "PENDING_IMAGE_APPROVAL"
APPROVED = "APPROVED_FOR_3D"
APPROVAL_LABELS = {PENDING: "Awaiting approval", APPROVED: "Approved for 3D"}
ROUTES = {
    "MESHY_INPUT": "Meshy input",
    "BLENDER_REFERENCE": "Blender reference",
    "BACKDROP_REFERENCE": "Backdrop reference",
}
CATEGORIES = {
    "critter": ("Characters", "Characters"),
    "furniture": ("Furniture", "Furniture"),
    "lighting_fixture": ("Furniture", "Lighting fixtures"),
    "apparatus_motif": ("Apparatus", "Apparatus"),
    "dressing": ("Props", "Props"),
    "architecture": ("Architecture", "Architecture"),
    "detail": ("Architecture", "Room details"),
}
GROUPS = ["Characters", "Furniture", "Apparatus", "Props", "Architecture"]
REQUIRED = (
    "image_id", "source_id", "title", "file", "route", "prompt", "references",
    "generated_source_path", "review_notes", "approval_status",
)
SOURCE_NUMBERS = (
    "unique_sources", "instances", "tri_target_per_instance", "tri_cap_per_instance",
    "tri_target_total", "tri_cap_total",
)


def png_info(path: Path) -> dict:
    """Check PNG signature, chunk structure/CRCs and IHDR; do not decode/edit pixels."""
    data = path.read_bytes()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("invalid PNG signature")
    if len(data) < 33 or data[8:16] != b"\x00\x00\x00\x0dIHDR":
        raise ValueError("missing first 13-byte IHDR")
    width, height, depth, color, compression, filtering, interlace = struct.unpack(
        ">IIBBBBB", data[16:29]
    )
    allowed_depths = {0: {1, 2, 4, 8, 16}, 2: {8, 16}, 3: {1, 2, 4, 8}, 4: {8, 16}, 6: {8, 16}}
    if not (0 < width <= 65535 and 0 < height <= 65535):
        raise ValueError("invalid or unsupported IHDR dimensions")
    if depth not in allowed_depths.get(color, set()) or compression or filtering or interlace not in (0, 1):
        raise ValueError("invalid IHDR encoding fields")
    offset, saw_data, saw_end = 8, False, False
    while offset < len(data):
        if offset + 12 > len(data):
            raise ValueError("truncated PNG chunk")
        length = struct.unpack(">I", data[offset:offset + 4])[0]
        end = offset + 12 + length
        if end > len(data):
            raise ValueError("PNG chunk exceeds file length")
        kind = data[offset + 4:offset + 8]
        expected_crc = struct.unpack(">I", data[end - 4:end])[0]
        if zlib.crc32(data[offset + 4:end - 4]) & 0xffffffff != expected_crc:
            raise ValueError("PNG chunk CRC mismatch")
        if kind == b"IDAT":
            saw_data = True
        if kind == b"IEND":
            if length != 0 or end != len(data):
                raise ValueError("invalid IEND or trailing PNG data")
            saw_end = True
        offset = end
    if not saw_data or not saw_end:
        raise ValueError("PNG missing IDAT/IEND")
    return {"pixel_width": width, "pixel_height": height, "bytes": len(data),
            "sha256": hashlib.sha256(data).hexdigest()}


def resolve_reference(value: str) -> Path:
    candidate = Path(value)
    if not candidate.is_absolute():
        candidate = PACK / candidate
    if candidate.is_file():
        return candidate.resolve()
    # A ZIP recipient can rebuild using the portable reference copies.
    portable = PACK / "refs" / Path(value).name
    if portable.is_file():
        return portable.resolve()
    raise ValueError(f"missing reference: {value}")


def collect() -> tuple[list[dict], list[dict], list[Path], dict[str, Path], Path, list[str]]:
    issues: list[str] = []
    source_path = PACK.parents[1] / "asset-manifest.csv"
    if not source_path.is_file():
        source_path = PACK / "source-manifest.csv"
    sources: list[dict] = []
    try:
        with source_path.open(newline="", encoding="utf-8-sig") as stream:
            sources = list(csv.DictReader(stream))
        if len({s["id"] for s in sources}) != len(sources):
            issues.append("Source CSV contains duplicate source IDs.")
        new_sources = {s["id"]: s for s in sources if s["new_or_reuse"] == "NEW"}
    except (OSError, KeyError, csv.Error) as error:
        issues.append(f"Cannot read source CSV: {error}")
        new_sources = {}
    if len(new_sources) != EXPECTED_NEW_SOURCES:
        issues.append(f"Expected {EXPECTED_NEW_SOURCES} NEW source families; found {len(new_sources)}.")

    records: list[dict] = []
    batches = sorted((PACK / "batches").glob("*.json"))
    for batch in batches:
        try:
            rows = json.loads(batch.read_text(encoding="utf-8"))
            if not isinstance(rows, list):
                raise ValueError("batch must be an array of image records")
            for row in rows:
                if not isinstance(row, dict):
                    raise ValueError("batch contains a non-object image record")
                records.append({**row, "batch_file": batch.relative_to(PACK).as_posix()})
        except (OSError, ValueError) as error:
            issues.append(f"{batch.name}: {error}")
    if len(records) != EXPECTED_IMAGES:
        issues.append(f"Expected {EXPECTED_IMAGES} image records; found {len(records)}.")

    seen_ids, seen_files, covered = set(), set(), set()
    refs: dict[str, Path] = {}
    for index, record in enumerate(records, 1):
        label = str(record.get("image_id", f"record {index}"))
        missing = [key for key in REQUIRED if key not in record]
        if missing:
            issues.append(f"{label}: missing metadata: {', '.join(missing)}")
            continue
        if any(not isinstance(record[key], str) or not record[key].strip()
               for key in REQUIRED if key != "references"):
            issues.append(f"{label}: required text metadata must be nonempty strings.")
            continue
        if label in seen_ids:
            issues.append(f"Duplicate image ID: {label}")
        seen_ids.add(label)
        source_id = record["source_id"]
        if source_id not in new_sources:
            issues.append(f"{label}: unknown or reused source ID {source_id}.")
        else:
            covered.add(source_id)
            source = dict(new_sources[source_id])
            try:
                for key in SOURCE_NUMBERS:
                    source[key] = int(source[key])
                if source["category"] not in CATEGORIES:
                    raise ValueError(f"unmapped category {source['category']}")
                record["source"] = source
                record["category"] = source["category"]
                record["group"] = CATEGORIES[source["category"]][0]
                record["budget_scope"] = "Complete source family per instance; split components share this budget."
            except (KeyError, ValueError) as error:
                issues.append(f"{label}: invalid source metadata: {error}")
        if label != source_id and not label.startswith(source_id + "-"):
            issues.append(f"{label}: image ID must equal its source ID or start with source ID plus '-'.")
        if record["route"] not in ROUTES:
            issues.append(f"{label}: invalid route {record['route']}.")
        if record["approval_status"] not in APPROVAL_LABELS:
            issues.append(f"{label}: unsupported image approval status {record['approval_status']}.")
        try:
            rel = Path(record["file"])
            path = (PACK / rel).resolve()
            if rel.is_absolute() or ".." in rel.parts or not path.is_relative_to((PACK / "images").resolve()):
                raise ValueError("image file must be a safe images-relative path")
            if path.suffix.lower() != ".png":
                raise ValueError("image filename must end in .png")
            canonical = str(path).casefold()
            if canonical in seen_files:
                issues.append(f"Duplicate image file: {record['file']}")
            seen_files.add(canonical)
            record["file"] = rel.as_posix()
            image_data = png_info(path)
            if record.get("sha256") and record["sha256"].lower() != image_data["sha256"]:
                issues.append(f"{label}: recorded image SHA-256 does not match file.")
            record.update(image_data)
        except (OSError, ValueError) as error:
            issues.append(f"{label}: {error}")
        values = record["references"]
        if not isinstance(values, list) or not values or any(not isinstance(v, str) or not v for v in values):
            issues.append(f"{label}: references must be a nonempty list of paths.")
            continue
        portable_refs = []
        for value in values:
            try:
                reference = resolve_reference(value)
                portable = "refs/" + reference.name
                if portable in refs and refs[portable] != reference:
                    if refs[portable].read_bytes() != reference.read_bytes():
                        raise ValueError(f"reference basename collision: {reference.name}")
                refs[portable] = reference
                portable_refs.append(portable)
            except (OSError, ValueError) as error:
                issues.append(f"{label}: {error}")
        record["original_references"] = values
        record["references"] = portable_refs
    missing_sources = sorted(set(new_sources) - covered)
    if missing_sources:
        issues.append("Missing source coverage: " + ", ".join(missing_sources))
    expected_refs = {"room-concept-v10.png", "geometry-study-v09.png"}
    if not expected_refs.issubset({Path(name).name for name in refs}):
        issues.append("Both approved visual references must be present.")
    for reference in refs.values():
        try:
            png_info(reference)
        except (OSError, ValueError) as error:
            issues.append(f"Reference {reference.name}: {error}")
    for document in ("GENERATION-BRIEF.md", "README.md"):
        if not (PACK / document).is_file():
            issues.append(f"Missing {document}.")
    if any(r.get("approval_status") == APPROVED for r in records) and not (PACK / "APPROVAL.md").is_file():
        issues.append("Approved records require the explicit APPROVAL.md decision record.")
    return records, sources, batches, refs, source_path, issues


def esc(value: object) -> str:
    return html.escape(str(value), quote=True)


def url(path: str) -> str:
    return quote(path, safe="/")


def approval_summary(records: list[dict]) -> tuple[str, str, str]:
    approved_count = sum(r["approval_status"] == APPROVED for r in records)
    if approved_count == len(records):
        return APPROVED, "All approved for 3D", "approved"
    if approved_count == 0:
        return PENDING, "All awaiting image approval", "pending"
    return "PARTIALLY_APPROVED", f"{approved_count} approved; {len(records) - approved_count} awaiting approval", "pending"


def card(record: dict) -> str:
    source = record["source"]
    search = " ".join(str(record.get(key, "")) for key in ("image_id", "source_id", "title", "category", "group"))
    return f'''<article class="card" data-search="{esc(search.casefold())}" data-category="{esc(record['category'])}" data-route="{esc(record['route'])}">
<a class="image-link" href="{url(record['file'])}" target="_blank" rel="noopener" aria-label="Open full image: {esc(record['title'])}"><img src="{url(record['file'])}" alt="{esc(record['title'])}" width="{record['pixel_width']}" height="{record['pixel_height']}" loading="lazy" decoding="async"></a>
<div class="card-body"><div class="eyebrow">{esc(record['image_id'])}<span class="{esc(record['approval_status'])}">{esc(APPROVAL_LABELS[record['approval_status']])}</span></div><h3>{esc(record['title'])}</h3><p class="source">Source {esc(record['source_id'])} · {esc(source['name'])}</p><div class="route {esc(record['route'])}">{esc(ROUTES[record['route']])}</div>
<dl><div><dt>Source dimensions</dt><dd>{esc(source['dimensions_m'])} m</dd></div><div><dt>Source triangle target / cap</dt><dd>{source['tri_target_per_instance']:,} / {source['tri_cap_per_instance']:,}</dd></div><div><dt>Image</dt><dd>{record['pixel_width']} × {record['pixel_height']} px</dd></div></dl>
<details><summary>Review note</summary><p>{esc(record['review_notes'])}</p></details><a class="prompt-link" href="{url(record['batch_file'])}" target="_blank" rel="noopener">Exact prompt &amp; provenance ↗</a></div></article>'''


def gallery(records: list[dict]) -> str:
    _, approval_label, approval_class = approval_summary(records)
    approval_link = '<a href="APPROVAL.md">Approval record</a>' if (PACK / "APPROVAL.md").is_file() else ""
    groups = []
    for group in GROUPS:
        entries = sorted((r for r in records if r["group"] == group), key=lambda r: r["image_id"])
        if entries:
            groups.append(f'<section class="asset-group" aria-label="{group}"><div class="group-heading"><h2>{group}</h2><span>{len(entries)} images</span></div><div class="grid">' + "\n".join(card(r) for r in entries) + '</div></section>')
    category_options = ''.join(f'<option value="{esc(key)}">{esc(value[1])}</option>' for key, value in CATEGORIES.items())
    route_options = ''.join(f'<option value="{key}">{label}</option>' for key, label in ROUTES.items())
    return '''<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="color-scheme" content="light"><title>Dr. Mole's Laboratory · Asset review v01</title>
<style>
:root{--ink:#233e4c;--muted:#647780;--line:#d7e1e4;--paper:#f4f7f6;--accent:#326b72;--card:#fff}*{box-sizing:border-box}body{margin:0;background:var(--paper);color:var(--ink);font:15px/1.55 system-ui,-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif}a{color:var(--accent)}button,input,select{font:inherit}main{max-width:1540px;margin:auto;padding:42px 34px 70px}.masthead{display:flex;justify-content:space-between;gap:16px;color:var(--muted);font-size:12px;letter-spacing:.12em;text-transform:uppercase}.hero{padding:32px 0 26px;border-bottom:1px solid var(--line)}h1{font-size:clamp(32px,4.7vw,58px);line-height:1.08;letter-spacing:-.045em;margin:0 0 16px;max-width:860px}h1 span{color:#6b929e}.intro{font-size:18px;color:var(--muted);max-width:790px;margin:0}.pill-row,.links{display:flex;gap:10px;flex-wrap:wrap;margin-top:22px}.pill{padding:7px 12px;border:1px solid var(--line);background:#fff;border-radius:99px;font-size:13px}.pill.pending{background:#fbf0d9;border-color:#edd7ac;color:#805f26}.pill.approved{background:#e4f1ee;border-color:#b8d8cb;color:#2f6c62}.eyebrow span.APPROVED_FOR_3D{color:#2f6c62}.guide{display:grid;grid-template-columns:repeat(3,1fr);gap:18px;margin:26px 0}.guide article{padding:19px 21px;background:#e8eff0;border-radius:12px}.guide h2{font-size:15px;margin:0 0 6px}.guide p{font-size:13px;color:#526b76;margin:0}.links{font-size:13px;margin:0 0 26px;gap:20px}.toolbar{position:sticky;top:0;z-index:2;display:flex;align-items:end;gap:12px;padding:16px 0;background:#f4f7f6f5;border-bottom:1px solid var(--line);backdrop-filter:blur(8px)}.field{display:flex;flex-direction:column;gap:5px;min-width:170px}.field.search{flex:1}.field label{font-size:11px;text-transform:uppercase;letter-spacing:.08em;font-weight:650;color:var(--muted)}input,select{border:1px solid #c8d7dc;border-radius:8px;background:#fff;color:var(--ink);padding:10px 12px;min-height:44px;width:100%}input:focus,select:focus,a:focus-visible{outline:3px solid #80adb4;outline-offset:2px}.count{white-space:nowrap;padding-bottom:12px;font-size:12px;color:var(--muted)}.group-heading{display:flex;align-items:center;justify-content:space-between;margin:32px 0 15px}.group-heading h2{font-size:24px;letter-spacing:-.025em;margin:0}.group-heading span{font-size:12px;color:var(--muted)}.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(270px,1fr));gap:19px}.card{overflow:hidden;background:var(--card);border:1px solid var(--line);border-radius:13px;box-shadow:0 3px 12px #29495705}.image-link{display:flex;align-items:center;justify-content:center;height:265px;background:#e7e7e5;border-bottom:1px solid var(--line)}.image-link img{width:100%;height:100%;object-fit:contain}.card-body{padding:17px 18px 18px}.eyebrow{display:flex;justify-content:space-between;gap:8px;align-items:center;font-size:11px;font-weight:700;letter-spacing:.06em;color:var(--muted)}.eyebrow span{font-size:10px;font-weight:500;letter-spacing:0;color:#8a6b37}h3{font-size:18px;line-height:1.3;margin:8px 0 5px}.source{font-size:11px;color:var(--muted);margin:0 0 12px}.route{display:inline-block;padding:4px 8px;border-radius:5px;font-size:11px;background:#e4f1ee;color:#2f6c62}.route.BLENDER_REFERENCE{background:#e8edf5;color:#4b6283}.route.BACKDROP_REFERENCE{background:#eee9f2;color:#79608b}dl{margin:14px 0;font-size:11px}dl div{display:flex;gap:8px;justify-content:space-between;padding:4px 0;border-bottom:1px solid #edf1f2}dt{color:var(--muted)}dd{margin:0;text-align:right;font-variant-numeric:tabular-nums}details{font-size:12px;color:var(--muted);margin:12px 0}summary{cursor:pointer;color:var(--ink)}details p{margin:8px 0}.prompt-link{font-size:12px;text-decoration-thickness:1px;text-underline-offset:3px}.empty{padding:40px;border:1px dashed var(--line);border-radius:12px;text-align:center;color:var(--muted)}footer{margin-top:38px;padding-top:20px;border-top:1px solid var(--line);font-size:12px;color:var(--muted)}[hidden]{display:none!important}@media(max-width:740px){main{padding:24px 18px 45px}.guide{grid-template-columns:1fr;gap:10px}.toolbar{position:static;flex-wrap:wrap}.field.search{flex-basis:100%}.field{flex:1;min-width:130px}.count{flex-basis:100%;padding:0}.masthead{font-size:10px}.grid{grid-template-columns:repeat(auto-fill,minmax(250px,1fr))}}@media print{.toolbar{position:static}.card{break-inside:avoid}.grid{grid-template-columns:repeat(3,1fr)}.image-link{height:180px}}
</style></head><body><main>
<header class="masthead"><span>Dr. Mole's Laboratory</span><span>VR environment · v01</span></header>
<section class="hero"><h1>The laboratory,<br><span>piece by piece.</span></h1><p class="intro">Individual asset designs for the approved laboratory. Open any image at full size and inspect its recorded approval state, source dimensions and production route.</p><div class="pill-row"><span class="pill">62 design images</span><span class="pill">49 new source families</span><span class="pill ''' + approval_class + '''">''' + esc(approval_label) + '''</span></div></section>
<section class="guide" aria-label="How to review"><article><h2>Choose the production route</h2><p>Meshy inputs are intended for image-to-3D once the shown design approval is recorded. Blender references guide directly authored modular pieces. The window backdrop is a separate flat design reference.</p></article><article><h2>Glass stays separate</h2><p>Pale aqua glass shapes are empty geometry proxies. Rebuild panes, transparent materials and any live contents separately in Blender and Unity; the image is a reconstruction aid.</p></article><article><h2>Images are not completed assets</h2><p>This catalog contains design images only; production task outcomes are tracked separately. Source dimensions and triangle budgets constrain the complete family, shared by its split components. Headset performance is untested.</p></article></section>
<nav class="links" aria-label="Pack documents"><a href="refs/room-concept-v10.png" target="_blank" rel="noopener">Approved room ↗</a><a href="refs/geometry-study-v09.png" target="_blank" rel="noopener">Geometry reference ↗</a><a href="README.md">Pack guide</a>''' + approval_link + '''<a href="GENERATION-BRIEF.md">Generation brief</a><a href="input-index.csv">Image index CSV</a><a href="source-manifest.csv">Source dimensions and budgets</a><a href="manifest.json">Merged manifest</a><a href="validation.json">File validation</a></nav>
<div class="toolbar"><div class="field search"><label for="search">Find an asset</label><input id="search" type="search" placeholder="Search title, image ID or source ID" autocomplete="off"></div><div class="field"><label for="category">Category</label><select id="category"><option value="">All categories</option>''' + category_options + '''</select></div><div class="field"><label for="route">Production route</label><select id="route"><option value="">All routes</option>''' + route_options + '''</select></div><output class="count" id="count" aria-live="polite">62 of 62 images</output></div>
<noscript><p>All images are shown below. Search and filters require local JavaScript; no network connection is used.</p></noscript>
''' + "\n".join(groups) + '''
<p class="empty" id="empty" hidden>No matching assets. Clear the search or choose another filter.</p>
<footer>File integrity and source coverage validated. Design approval is recorded separately and shown per image; file validation is not a mesh validation result or device performance evidence. Exact prompts and generation provenance are preserved in the linked batch JSON files. This catalog runs offline without external services.</footer>
</main><script>
(() => {const cards=[...document.querySelectorAll('.card')], groups=[...document.querySelectorAll('.asset-group')], search=document.getElementById('search'), category=document.getElementById('category'), route=document.getElementById('route');
function filter(){const terms=search.value.trim().toLocaleLowerCase().split(/\\s+/).filter(Boolean);let visible=0;cards.forEach(card=>{const match=terms.every(term=>card.dataset.search.includes(term))&&(!category.value||card.dataset.category===category.value)&&(!route.value||card.dataset.route===route.value);card.hidden=!match;if(match)visible++;});groups.forEach(group=>{const n=[...group.querySelectorAll('.card')].filter(card=>!card.hidden).length;group.hidden=n===0;group.querySelector('.group-heading span').textContent=n+' image'+(n===1?'':'s');});document.getElementById('count').textContent=visible+' of '+cards.length+' images';document.getElementById('empty').hidden=visible!==0;}[search,category,route].forEach(control=>control.addEventListener('input',filter));filter();})();
</script></body></html>
'''


def write_pack(records: list[dict], sources: list[dict], batches: list[Path], refs: dict[str, Path], source_path: Path) -> Path:
    records.sort(key=lambda r: (GROUPS.index(r["group"]), r["image_id"]))
    approval_status, approval_label, _ = approval_summary(records)
    approval_record = "APPROVAL.md" if (PACK / "APPROVAL.md").is_file() else None
    for portable, source in refs.items():
        target = PACK / portable
        target.parent.mkdir(parents=True, exist_ok=True)
        if target.resolve() != source.resolve():
            shutil.copy2(source, target)
    snapshot = PACK / "source-manifest.csv"
    if source_path.resolve() != snapshot.resolve():
        shutil.copy2(source_path, snapshot)
    manifest = {
        "schema_version": 1, "pack": "vr-laboratory-inputs-v01",
        "image_count": len(records), "new_source_count": EXPECTED_NEW_SOURCES,
        "approval_status": approval_status, "approval_record": approval_record,
        "three_d_generation": "TRACKED_SEPARATELY_FROM_INPUT_PACK",
        "validation": {"status": "PASSED_FILE_VALIDATION", "checks": [
            "62 unique image IDs and image paths", "49 NEW source families covered",
            "PNG signatures, IHDR dimensions, chunk CRCs and IEND", "image SHA-256",
            "required metadata", "reference files exist and validate as PNGs"
        ], "exclusions": ["image approval", "pixel decoding", "mesh quality", "target/device performance"]},
        "sources": sources, "images": records,
    }
    (PACK / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    validation = {
        **manifest["validation"], "expected_image_count": EXPECTED_IMAGES,
        "actual_image_count": len(records), "expected_new_source_count": EXPECTED_NEW_SOURCES,
        "actual_new_source_count": len({r["source_id"] for r in records}),
        "covered_source_ids": sorted({r["source_id"] for r in records}),
        "missing_source_ids": [], "duplicate_image_ids": [], "duplicate_files": [],
        "approval_status": approval_status, "approval_record": approval_record,
        "three_d_generation": "TRACKED_SEPARATELY_FROM_INPUT_PACK",
        "mesh_validation": "NOT_RUN", "pico_device_validation": "NOT_RUN",
        "quest_device_validation": "NOT_RUN",
        "browser_preview": {"status": "NOT_RUN", "reason": "In-app browser file:// preview was rejected by URL policy. No alternate browser or server workaround was used; HTML structure and local links were checked directly."},
        "images": [{key: r[key] for key in ("image_id", "source_id", "file", "pixel_width", "pixel_height", "bytes", "sha256")}
                   for r in records],
        "references": [{"file": portable, **png_info(PACK / portable)} for portable in sorted(refs)],
    }
    (PACK / "validation.json").write_text(json.dumps(validation, indent=2) + "\n", encoding="utf-8")
    fields = ["image_id", "source_id", "title", "category", "route", "file", "approval_status",
              "pixel_width", "pixel_height", "sha256", "source_dimensions_m",
              "source_tri_target_per_instance", "source_tri_cap_per_instance", "batch_file"]
    with (PACK / "input-index.csv").open("w", newline="", encoding="utf-8") as stream:
        writer = csv.DictWriter(stream, fieldnames=fields)
        writer.writeheader()
        for record in records:
            row = {key: record.get(key, "") for key in fields}
            row.update(source_dimensions_m=record["source"]["dimensions_m"],
                       source_tri_target_per_instance=record["source"]["tri_target_per_instance"],
                       source_tri_cap_per_instance=record["source"]["tri_cap_per_instance"])
            writer.writerow(row)
    (PACK / "index.html").write_text(gallery(records), encoding="utf-8")
    (PACK / "PACK-README.md").write_text(
        "# Laboratory image review pack v01\n\nOpen `index.html` in a browser. It works offline.\n\n"
        f"62 design images cover 49 NEW source families. {approval_label}. Production task outcomes are tracked separately from this input pack.\n\n"
        + ("Explicit decision and approved IDs: `APPROVAL.md`.\n\n" if approval_record else "") +
        "- `images/`: full-size PNGs.\n- `batches/`: original exact prompts and generation provenance.\n"
        "- `refs/`: approved room/style images and any targeted-correction reference, each copied once for portability.\n"
        "- `manifest.json`: merged records, portable reference links, file validation and source budgets.\n"
        "- `input-index.csv`: image lookup. `source-manifest.csv`: unmodified source specification snapshot.\n\n"
        "Batch JSON preserves historical absolute paths. Portable copies are linked in the merged manifest. "
        "The generation brief's original repository links point to the corresponding `refs/` images and "
        "`source-manifest.csv` in this portable pack.\n\n"
        "Dimensions and triangle budgets describe the complete source family; split component images share them. "
        "Glass geometry proxies are reconstruction references, not final transparent materials. "
        "File validation does not establish image approval, final mesh quality, or headset performance.\n",
        encoding="utf-8",
    )
    files = [PACK / name for name in ("index.html", "manifest.json", "validation.json", "input-index.csv", "source-manifest.csv",
                                      "GENERATION-BRIEF.md", "README.md", "PACK-README.md", "build_review_pack.py")]
    if approval_record:
        files.append(PACK / approval_record)
    files += batches + [PACK / r["file"] for r in records] + [PACK / name for name in refs]
    archive = PACK.parent / "vr-laboratory-inputs-v01.zip"
    temporary = archive.with_suffix(".zip.tmp")
    with zipfile.ZipFile(temporary, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as bundle:
        for path in sorted(set(files)):
            bundle.write(path, "vr-laboratory-inputs-v01/" + path.relative_to(PACK).as_posix())
    with zipfile.ZipFile(temporary) as bundle:
        failed = bundle.testzip()
        if failed:
            raise ValueError(f"ZIP verification failed for {failed}")
    temporary.replace(archive)
    return archive


def main() -> int:
    records, sources, batches, refs, source_path, issues = collect()
    if issues:
        print("NOT BUILT: image pack is incomplete or invalid; no finished catalog or ZIP was written.")
        for issue in issues:
            print("- " + issue)
        return 2
    try:
        archive = write_pack(records, sources, batches, refs, source_path)
    except (OSError, ValueError, zipfile.BadZipFile) as error:
        print(f"PACKAGING FAILED: {error}", file=sys.stderr)
        return 1
    print(f"PASSED file validation: {len(records)} images across {EXPECTED_NEW_SOURCES} NEW source families.")
    print(f"Catalog: {PACK / 'index.html'}")
    print(f"ZIP: {archive}")
    print(f"Image approval: {approval_summary(records)[1]}. Production and device results are tracked separately.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
