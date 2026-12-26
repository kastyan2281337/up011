import argparse
import difflib
import importlib.util
import json
import os
import re
import subprocess
import sys
import warnings

# Silence noisy PyTorch deprecation warnings so stdout JSON stays clean
warnings.filterwarnings("ignore")

# Ensure UTF-8 stdout/stderr on Windows
if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")
if hasattr(sys.stderr, "reconfigure"):
    sys.stderr.reconfigure(encoding="utf-8")

os.environ.setdefault("LOG_LEVEL", "ERROR")

# Official fixed vocabulary for Russian passport issuing authorities & labels
# Used strictly for multi-engine consensus correction (NEVER applied to personal names).
PASSPORT_FIXED_VOCAB = {
    "РОССИЙСКАЯ", "ФЕДЕРАЦИЯ", "РОССИИ", "РОССИЙСКОЙ", "ФЕДЕРАЦИИ",
    "ОТДЕЛОМ", "ОТДЕЛЕНИЕМ", "УФМС", "ОУФМС", "ГУ", "МВД", "ОВД", "ОМВД",
    "ВНУТРЕННИХ", "ДЕЛ", "ПО", "ГОР.", "ГОР", "ГОРОДА", "ОКРУГА", "РАЙОНУ",
    "РАЙОНА", "ОБЛАСТИ", "ОБЛ.", "КРАЮ", "КРАЯ", "РЕСПУБЛИКЕ", "РЕСПУБЛИКИ",
    "ПАСПОРТ", "ВЫДАН", "МУЖ.", "ЖЕН.", "МОСКВЕ", "МОСКВА", "МОСКОВСКОЙ",
    "САНКТ-ПЕТЕРБУРГУ", "САНКТ-ПЕТЕРБУРГ", "ПЕТЕРБУРГА",
}


def configure_models_dir():
    models_dir = os.environ.get("OCR_MODELS_DIR", "").strip()
    if not models_dir:
        for candidate in (
            r"Z:\agdownloads\ocr_models",
            r"D:\antigravity\up01\.ocr-env\models",
        ):
            if os.path.isdir(candidate):
                models_dir = candidate
                break

    if not models_dir:
        return None

    easy_dir = os.path.join(models_dir, "easyocr")
    rapid_dir = os.path.join(models_dir, "rapidocr")
    paddle_dir = os.path.join(models_dir, "paddleocr")
    torch_dir = os.path.join(models_dir, "torch")
    hf_dir = os.path.join(models_dir, "hf")
    tmp_dir = os.path.join(models_dir, "tmp")
    for d in (easy_dir, rapid_dir, paddle_dir, torch_dir, hf_dir, tmp_dir):
        os.makedirs(d, exist_ok=True)

    os.environ["EASYOCR_MODULE_PATH"] = easy_dir
    os.environ["TORCH_HOME"] = torch_dir
    os.environ["PADDLE_HOME"] = paddle_dir
    os.environ["PADDLEX_HOME"] = paddle_dir
    os.environ["HF_HOME"] = hf_dir
    os.environ["HOME"] = paddle_dir
    os.environ["USERPROFILE"] = paddle_dir
    os.environ["TEMP"] = tmp_dir
    os.environ["TMP"] = tmp_dir
    return {
        "root": models_dir,
        "easyocr": easy_dir,
        "rapidocr": rapid_dir,
        "paddle": paddle_dir,
        "torch": torch_dir,
        "tmp": tmp_dir,
    }


def _find_rapid_models(dirs):
    search_dirs = []
    if dirs:
        search_dirs.extend([dirs["rapidocr"], dirs["paddle"]])
    try:
        import rapidocr
        search_dirs.append(os.path.join(os.path.dirname(rapidocr.__file__), "models"))
    except Exception:
        pass

    def find_file(name):
        for d in search_dirs:
            if d:
                p = os.path.join(d, name)
                if os.path.isfile(p):
                    return p
        return None

    return {
        "v6_det": find_file("PP-OCRv6_det_small.onnx"),
        "v6_rec": find_file("PP-OCRv6_rec_small.onnx"),
        "cls": find_file("ch_ppocr_mobile_v2.0_cls_mobile.onnx"),
        "v5_det": find_file("ch_PP-OCRv5_det_server.onnx") or find_file("ch_PP-OCRv5_det_mobile.onnx"),
        "v5_cls": find_file("ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx"),
        "v5_eslav_rec": find_file("eslav_PP-OCRv5_rec_mobile.onnx"),
        "v5_eslav_dict": find_file("ppocrv5_eslav_dict.txt"),
        "v5_cyr_rec": find_file("cyrillic_PP-OCRv5_rec_mobile.onnx"),
        "v5_cyr_dict": find_file("ppocrv5_cyrillic_dict.txt"),
    }


def _build_rapid_ocr(dirs, prefer_cyrillic=False):
    if importlib.util.find_spec("rapidocr") is None:
        return None, None
    import logging
    logging.getLogger("RapidOCR").setLevel(logging.ERROR)
    from rapidocr import EngineType, RapidOCR

    m = _find_rapid_models(dirs)

    if prefer_cyrillic and m["v5_det"] and m["v5_eslav_rec"]:
        params = {
            "Det.engine_type": EngineType.ONNXRUNTIME,
            "Rec.engine_type": EngineType.ONNXRUNTIME,
            "Det.model_path": m["v5_det"],
            "Rec.model_path": m["v5_eslav_rec"],
        }
        if m["v5_eslav_dict"]:
            params["Rec.rec_keys_path"] = m["v5_eslav_dict"]
        if m["v5_cls"] or m["cls"]:
            params["Cls.model_path"] = m["v5_cls"] or m["cls"]
        return RapidOCR(params=params), "RapidOCR (PP-OCRv5 eslav)"

    if prefer_cyrillic and m["v5_det"] and m["v5_cyr_rec"]:
        params = {
            "Det.engine_type": EngineType.ONNXRUNTIME,
            "Rec.engine_type": EngineType.ONNXRUNTIME,
            "Det.model_path": m["v5_det"],
            "Rec.model_path": m["v5_cyr_rec"],
        }
        if m["v5_cyr_dict"]:
            params["Rec.rec_keys_path"] = m["v5_cyr_dict"]
        if m["v5_cls"] or m["cls"]:
            params["Cls.model_path"] = m["v5_cls"] or m["cls"]
        return RapidOCR(params=params), "RapidOCR (PP-OCRv5 cyrillic)"

    params = {
        "Det.engine_type": EngineType.ONNXRUNTIME,
        "Rec.engine_type": EngineType.ONNXRUNTIME,
        "Global.use_det": True,
        "Global.use_cls": True,
        "Global.use_rec": True,
        "Global.text_score": 0.30,
    }
    if m["v6_det"]:
        params["Det.model_path"] = m["v6_det"]
    if m["v6_rec"]:
        params["Rec.model_path"] = m["v6_rec"]
    if m["cls"]:
        params["Cls.model_path"] = m["cls"]
    return RapidOCR(params=params), "RapidOCR (PP-OCRv6)"


def _read_image_unicode(path: str):
    import cv2
    import numpy as np
    data = np.fromfile(path, dtype=np.uint8)
    if data.size == 0:
        return None
    return cv2.imdecode(data, cv2.IMREAD_COLOR)


def _auto_crop_margins(img):
    """Trim pure-white or near-uniform margins (e.g. scans placed on left of white canvas)."""
    import cv2
    import numpy as np
    gray = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY)
    # Find pixels significantly darker than pure white background
    mask = gray < 242
    coords = np.argwhere(mask)
    if coords.size == 0:
        return img
    y0, x0 = coords.min(axis=0)
    y1, x1 = coords.max(axis=0)
    h, w = gray.shape
    ch, cw = y1 - y0, x1 - x0
    # Only crop if meaningful whitespace (> 8% margin saved) and content stays large enough
    if cw > w * 0.25 and ch > h * 0.25 and (cw < w * 0.92 or ch < h * 0.92):
        pad = 12
        return img[max(0, y0 - pad):min(h, y1 + pad), max(0, x0 - pad):min(w, x1 + pad)]
    return img


def _preprocess_images(img):
    """Auto-crop whitespace, upscale small photos, and extract RED channel
    (suppresses pink/magenta Russian passport guilloche background pattern!)."""
    import cv2
    cropped = _auto_crop_margins(img)
    h, w = cropped.shape[:2]
    max_side = max(h, w)
    if max_side < 1800:
        scale = min(3.0, 2000.0 / max(1, max_side))
        color = cv2.resize(cropped, None, fx=scale, fy=scale, interpolation=cv2.INTER_CUBIC)
    elif max_side > 2600:
        scale = 2400.0 / max_side
        color = cv2.resize(cropped, None, fx=scale, fy=scale, interpolation=cv2.INTER_AREA)
    else:
        color = cropped

    # OpenCV BGR: index 2 = Red channel (pink/red passport lines vanish toward white)
    red_ch = color[:, :, 2]
    blur = cv2.GaussianBlur(red_ch, (0, 0), 1.4)
    sharp_red = cv2.addWeighted(red_ch, 1.45, blur, -0.45, 0)
    return color, red_ch, sharp_red


def _extract_rapid_items(res):
    items = []
    if hasattr(res, "txts") and res.txts:
        scores = list(res.scores) if getattr(res, "scores", None) else []
        for idx, txt in enumerate(res.txts):
            if txt:
                sc = float(scores[idx]) if idx < len(scores) else 0.0
                items.append((str(txt).strip(), sc))
    elif isinstance(res, tuple) and res[0]:
        for it in res[0]:
            if len(it) >= 3:
                items.append((str(it[1]).strip(), float(it[2])))
    return items


def _find_vertical_passport_series_number(rapid_ocr, color_img):
    import cv2
    h, w = color_img.shape[:2]
    if w < 100 or h < 100:
        return [], []
    # After auto-cropping whitespace, vertical series & number sit in the right ~26%
    strip = cv2.rotate(color_img[:, int(w * 0.74):], cv2.ROTATE_90_COUNTERCLOCKWISE)
    res = rapid_ocr(strip)
    tokens, confs = [], []
    for txt, sc in _extract_rapid_items(res):
        if sc < 0.50:
            continue
        # Never mistake MRZ bottom line fragments ("4151218910003<50") for vertical series/number
        if "<" in txt or "RUS" in txt.upper() or len(re.sub(r"[^0-9]", "", txt)) > 10:
            continue
        clean = re.sub(r"[^0-9]", "", txt)
        if clean:
            tokens.append(clean)
            confs.append(sc)
    found = []
    i = 0
    while i < len(tokens):
        t = tokens[i]
        if len(t) == 10:
            found.append(f"{t[:2]} {t[2:4]} {t[4:]}")
            i += 1
            continue
        if len(t) == 2 and i + 2 < len(tokens) and len(tokens[i + 1]) == 2 and len(tokens[i + 2]) == 6:
            found.append(f"{t} {tokens[i + 1]} {tokens[i + 2]}")
            i += 3
            continue
        if len(t) == 4 and i + 1 < len(tokens) and len(tokens[i + 1]) == 6:
            found.append(f"{t[:2]} {t[2:]} {tokens[i + 1]}")
            i += 2
            continue
        i += 1
    return list(dict.fromkeys(found)), confs


def _is_mrz_candidate(txt: str) -> bool:
    u = re.sub(r"\s+", "", txt.upper())
    if len(u) < 20:
        return False
    if u.startswith("PNRUS") or u.startswith("PMRUS"):
        return True
    if "<<" in u and ("RUS" in u or "RU5" in u or u.count("<") >= 4):
        return True
    if re.search(r"RU[S5]\d{6}", u):
        return True
    return False


def _extract_special_rapid_lines(rapid_items):
    mrz_lines = []
    series_nums = []
    dates = []
    codes = []
    snils = []
    cert_nums = []
    confs = []

    for txt, sc in rapid_items:
        compact = re.sub(r"\s+", "", txt)
        if _is_mrz_candidate(txt) and sc >= 0.45:
            mrz_lines.append(compact.upper())
            confs.append(sc)
            continue
        if sc >= 0.70:
            # Horizontal passport series & number: "45 10 123456" or "4510 123456"
            for m in re.finditer(r"\b(\d{2})\s*(\d{2})\s+(\d{6})\b", txt):
                sn = f"{m.group(1)} {m.group(2)} {m.group(3)}"
                series_nums.append(sn)
                confs.append(sc)
            for m in re.finditer(r"\b\d{2}\.\d{2}\.\d{4}\b", txt):
                dates.append(m.group(0))
                confs.append(sc)
            for m in re.finditer(r"\b\d{3}-\d{3}\b", txt):
                codes.append(m.group(0))
                confs.append(sc)
            for m in re.finditer(r"\b\d{3}[-\s]?\d{3}[-\s]?\d{3}[-\s]?\d{2}\b", txt):
                snils.append(m.group(0))
                confs.append(sc)
            for m in re.finditer(r"\b\d{14}\b", compact):
                cert_nums.append(m.group(0))
                confs.append(sc)

    return {
        "mrz": list(dict.fromkeys(mrz_lines)),
        "series_nums": list(dict.fromkeys(series_nums)),
        "dates": list(dict.fromkeys(dates)),
        "codes": list(dict.fromkeys(codes)),
        "snils": list(dict.fromkeys(snils)),
        "cert_nums": list(dict.fromkeys(cert_nums)),
        "confs": confs,
    }


def _find_tesseract_rus():
    for cand in (
        r"C:\Program Files\Tesseract-OCR\tesseract.exe",
        r"C:\Program Files (x86)\Tesseract-OCR\tesseract.exe",
    ):
        if os.path.isfile(cand):
            try:
                r = subprocess.run([cand, "--list-langs"], capture_output=True, text=True, timeout=10)
                if r.returncode == 0 and "rus" in (r.stdout + r.stderr).lower():
                    return cand
            except Exception:
                pass
    return None


def _run_tesseract_rus_tokens(tess_exe, gray_img, dirs):
    """Run Tesseract (rus) on the red channel and return clean uppercase words for consensus."""
    import cv2
    tmp_dir = dirs["tmp"] if dirs else os.environ.get("TEMP", ".")
    os.makedirs(tmp_dir, exist_ok=True)
    tmp_path = os.path.join(tmp_dir, "_tess_consensus.png")
    try:
        cv2.imwrite(tmp_path, gray_img)
        r = subprocess.run(
            [tess_exe, tmp_path, "stdout", "-l", "rus", "--psm", "6", "--dpi", "300"],
            capture_output=True, text=True, encoding="utf-8", errors="ignore", timeout=25
        )
        words = set()
        if r.returncode == 0:
            for w in re.findall(r"[А-ЯЁа-яё\-]{3,}\.?", r.stdout):
                words.add(w.upper())
        return words
    except Exception:
        return set()
    finally:
        try:
            if os.path.exists(tmp_path):
                os.remove(tmp_path)
        except Exception:
            pass


def _consensus_fix_fixed_vocab(line: str, tess_words: set[str]) -> str:
    """Safely fix OCR typos ONLY in fixed official Russian passport vocabulary
    when supported by exact dictionary or Tesseract-RUS consensus (never touches names)."""
    tokens = line.split()
    fixed = []
    for tok in tokens:
        clean = tok.strip(",:;\"'«»").upper()
        # Keep short tokens & punctuation as-is unless obvious Cyrillic/prefix typo for "ГОР."
        if clean in ("ТОР", "ТОР:", "ГОР:", "IOP", "IOP:"):
            fixed.append("ГОР.")
            continue
        m_gor = re.match(r"^(?:ТОР|ГОР|IOP)[:.,_]+([А-ЯЁA-Z\-]{2,})$", clean)
        if m_gor:
            fixed.append(f"ГОР. {m_gor.group(1)}")
            continue
        if clean in PASSPORT_FIXED_VOCAB:
            fixed.append(tok)
            continue
        # Only try fixed-vocab correction if Tesseract also saw the exact canonical word OR close 1-char typo
        replaced = None
        if len(clean) >= 4:
            for ref in PASSPORT_FIXED_VOCAB:
                if abs(len(clean) - len(ref)) <= 1 and len(ref) >= 4:
                    ratio = difflib.SequenceMatcher(None, clean, ref).ratio()
                    if ratio >= 0.75 and (ref in tess_words or ratio >= 0.80):
                        # Guard: do not turn surnames/ordinary words into authority words unless it's clearly a fixed term
                        if ref in ("УФМС", "ОУФМС", "РОССИИ", "РОССИЙСКАЯ", "ФЕДЕРАЦИЯ", "ОТДЕЛОМ", "ОТДЕЛЕНИЕМ", "ВНУТРЕННИХ", "ОКТЯБРЬСКОГО", "ОКРУГА", "РАЙОНУ", "РАЙОНА", "ОБЛАСТИ", "РЕСПУБЛИКЕ", "МОСКВЕ", "МОСКВА", "ГОРОДА"):
                            replaced = ref
                            break
        fixed.append(replaced if replaced else tok)
    return " ".join(fixed)


def _is_noise_or_dup_line(txt: str, special: dict) -> bool:
    t = txt.strip()
    if not t:
        return True
    # Isolated 1-2 character noise / passport ornament dots ("6", "5", "0/", "7 _")
    if len(re.sub(r"[\s\W_]+", "", t)) <= 1:
        return True
    if re.fullmatch(r"[\d\s/\\|_\-:;.,'\"#]+", t) and len(re.sub(r"\D", "", t)) <= 2:
        return True
    # Drop mangled EasyOCR dates when clean PP-OCRv6 date already exists
    if special["dates"]:
        if re.fullmatch(r"\d{2}\s*[.,\-]\s*\d{2}\s*[.,\-]\s*\d{3}\s*\d", t):
            return True
        if re.fullmatch(r"\d{4}\s*[.,\-лI]?\s*\d{3,4}", t):
            return True
        if re.fullmatch(r"\d{4}", t) and any(t in d for d in special["dates"]):
            return True
    # Drop mangled EasyOCR subdivision codes ("770 433", "292-0ОО") when clean PP-OCRv6 code exists
    if special["codes"]:
        norm_digits = re.sub(r"[ОоOo]", "0", t)
        if re.fullmatch(r"\d{3}[\s\-]\d{3}", norm_digits):
            return True
    return False


def _build_easyocr_reader(dirs, langs):
    import easyocr
    model_dir = dirs["easyocr"] if dirs else None
    has_local = bool(model_dir and os.path.isfile(os.path.join(model_dir, "cyrillic_g2.pth")))
    return easyocr.Reader(
        langs,
        gpu=False,
        verbose=False,
        model_storage_directory=model_dir,
        user_network_directory=model_dir,
        download_enabled=not has_local,
    )


def has_cyrillic_paddle_backend(dirs=None) -> bool:
    if importlib.util.find_spec("paddleocr") is not None:
        return True
    m = _find_rapid_models(dirs)
    if m["v5_det"] and (m["v5_eslav_rec"] or m["v5_cyr_rec"]):
        return True
    if dirs:
        custom_rec = os.path.join(dirs["paddle"], "cyrillic_rec.onnx")
        custom_dict = os.path.join(dirs["paddle"], "cyrillic_dict.txt")
        if os.path.exists(custom_rec) and os.path.exists(custom_dict):
            return True
    return False


def check_health():
    dirs = configure_models_dir()
    has_easy = importlib.util.find_spec("easyocr") is not None
    has_rapid = importlib.util.find_spec("rapidocr") is not None
    has_paddle_cyr = has_cyrillic_paddle_backend(dirs)
    has_hybrid = has_easy and has_rapid
    easy_models_ok = bool(
        dirs
        and os.path.isfile(os.path.join(dirs["easyocr"], "craft_mlt_25k.pth"))
        and os.path.isfile(os.path.join(dirs["easyocr"], "cyrillic_g2.pth"))
    )
    print(json.dumps({
        "ok": True,
        "hybrid": has_hybrid,
        "paddle": has_paddle_cyr or has_hybrid,
        "rapidocr_v6": has_rapid,
        "easyocr": has_easy,
        "offline_ready": easy_models_ok,
        "models_dir": dirs["root"] if dirs else None,
    }, ensure_ascii=False))


def run_hybrid(image_path: str, dirs):
    """v2 Local Offline Ensemble OCR for Russian passports & certificates:
    - Auto-crops whitespace margins + upscales small photos
    - RapidOCR PP-OCRv6 ONNX: MRZ, dates, subdivision codes, SNILS, horizontal & vertical series/number
    - EasyOCR (ru-ONLY) on RED channel: suppresses pink passport guilloche & avoids Latin/Cyrillic mix-ups
    - Tesseract (rus) on RED channel: multi-engine consensus to fix fixed legal vocabulary (e.g. УФМС)
    """
    if importlib.util.find_spec("easyocr") is None:
        print(json.dumps({
            "ok": False,
            "engine": "EasyOcrUnavailable",
            "error": "Библиотека EasyOCR не установлена в .ocr-env."
        }, ensure_ascii=False))
        return

    raw = _read_image_unicode(image_path)
    if raw is None:
        print(json.dumps({"ok": False, "engine": "InvalidImage", "error": "Не удалось прочитать изображение."}, ensure_ascii=False))
        return

    color, red_ch, _sharp_red = _preprocess_images(raw)
    all_lines = []
    all_confs = []
    used_parts = []

    # 1. RapidOCR (PP-OCRv6 ONNX) on auto-cropped color image
    special = {"mrz": [], "series_nums": [], "dates": [], "codes": [], "snils": [], "cert_nums": [], "confs": []}
    rapid_ocr, rapid_label = _build_rapid_ocr(dirs, prefer_cyrillic=True)
    if rapid_ocr is not None:
        used_parts.append(rapid_label)
        res = rapid_ocr(color)
        r_items = _extract_rapid_items(res)

        if "PP-OCRv5" in (rapid_label or ""):
            for txt, sc in r_items:
                if sc >= 0.45 and txt:
                    all_lines.append(txt)
                    all_confs.append(sc)

        special = _extract_special_rapid_lines(r_items)
        all_confs.extend(special["confs"])

        # Vertical right-edge scan (now accurate even on images with huge white margins!)
        if not special["series_nums"]:
            vert_series, v_confs = _find_vertical_passport_series_number(rapid_ocr, color)
            special["series_nums"].extend(vert_series)
            all_confs.extend(v_confs)

    # 2. Tesseract (rus) on RED channel for multi-engine consensus on fixed authority vocabulary
    tess_words = set()
    tess_exe = _find_tesseract_rus()
    if tess_exe:
        tess_words = _run_tesseract_rus_tokens(tess_exe, red_ch, dirs)
        if tess_words:
            used_parts.append("Tesseract-rus consensus")

    # 3. EasyOCR (ru-ONLY!) on RED channel — eliminates pink guilloche & Latin mix-ups!
    reader = _build_easyocr_reader(dirs, ["ru"])
    used_parts.append("EasyOCR ru (Red-ch)")
    ez_res = reader.readtext(red_ch, detail=1, paragraph=False, beamWidth=5)
    for item in (ez_res or []):
        if len(item) >= 3:
            txt = str(item[1]).strip()
            sc = float(item[2])
            if not txt or sc < 0.35:
                continue
            if _is_mrz_candidate(txt):
                # Use EasyOCR MRZ line only if PP-OCRv6 didn't already extract that line type
                norm_mrz = re.sub(r"\s+", "", txt).upper()
                is_l1 = norm_mrz.startswith(("PNRUS", "PMRUS")) or ("<<" in norm_mrz and "RUS" in norm_mrz and not re.match(r"^\d{6}", norm_mrz))
                has_l1 = any(m.startswith(("PNRUS", "PMRUS")) for m in special["mrz"])
                has_l2 = any(re.match(r"^\d{8,12}RU[S5]", m) for m in special["mrz"])
                if (is_l1 and not has_l1) or (not is_l1 and not has_l2 and re.search(r"^\d{6}", norm_mrz)):
                    # Fix common Cyrillic-to-MRZ lookalikes (М->M, В->B, А->A, С->C, Е->E, О->O, Р->P, Т->T, Х->H)
                    mrz_clean = norm_mrz.translate(str.maketrans("МВАСЕОРТХК", "MBACEOPTXK"))
                    special["mrz"].append(mrz_clean)
                    all_confs.append(sc)
                continue
            if _is_noise_or_dup_line(txt, special):
                continue
            fixed = _consensus_fix_fixed_vocab(txt, tess_words)
            all_lines.append(fixed)
            all_confs.append(sc)

    # Append crisp high-confidence PP-OCRv6 structured fields (deduplicated)
    existing_joined = "\n".join(all_lines)
    for sn in list(dict.fromkeys(special["series_nums"])):
        all_lines.append(f"Серия и номер: {sn}")
    for dt in special["dates"]:
        if dt not in existing_joined:
            all_lines.append(dt)
    for cd in special["codes"]:
        if cd not in existing_joined:
            all_lines.append(f"Код подразделения: {cd}")
    for sn in special["snils"]:
        if sn not in existing_joined:
            all_lines.append(f"СНИЛС: {sn}")
    for cn in special["cert_nums"]:
        if cn not in existing_joined:
            all_lines.append(cn)
    for ml in list(dict.fromkeys(special["mrz"])):
        all_lines.append(f"MRZ: {ml}")

    avg_conf = round(sum(all_confs) / len(all_confs), 2) if all_confs else None
    engine_name = "Hybrid v2 (" + " + ".join(used_parts) + ")"
    print(json.dumps({
        "ok": True,
        "engine": engine_name,
        "text": "\n".join(all_lines),
        "confidence": avg_conf,
    }, ensure_ascii=False))


def run_paddle(image_path: str, dirs):
    if importlib.util.find_spec("paddleocr") is not None:
        from paddleocr import PaddleOCR
        ocr = PaddleOCR(use_angle_cls=True, lang="ru", show_log=False)
        result = ocr.ocr(image_path, cls=True)
        lines, confs = [], []
        for page in (result or []):
            for item in (page or []):
                if len(item) >= 2 and isinstance(item[1], (list, tuple)):
                    txt, conf = item[1][0], float(item[1][1])
                    if txt:
                        lines.append(str(txt))
                        confs.append(conf)
        print(json.dumps({
            "ok": True,
            "engine": "PaddleOCR (ru)",
            "text": "\n".join(lines),
            "confidence": round(sum(confs) / len(confs), 2) if confs else None,
        }, ensure_ascii=False))
        return

    m = _find_rapid_models(dirs)
    if m["v5_det"] and (m["v5_eslav_rec"] or m["v5_cyr_rec"]):
        ocr, label = _build_rapid_ocr(dirs, prefer_cyrillic=True)
        raw = _read_image_unicode(image_path)
        color, _, _ = _preprocess_images(raw)
        items = _extract_rapid_items(ocr(color))
        lines = [t for t, sc in items if sc >= 0.35 and t]
        confs = [sc for t, sc in items if sc >= 0.35 and t]
        print(json.dumps({
            "ok": True,
            "engine": label,
            "text": "\n".join(lines),
            "confidence": round(sum(confs) / len(confs), 2) if confs else None,
        }, ensure_ascii=False))
        return

    run_hybrid(image_path, dirs)


def run_easyocr(image_path: str, dirs):
    if importlib.util.find_spec("easyocr") is None:
        print(json.dumps({
            "ok": False,
            "engine": "EasyOcrUnavailable",
            "error": "Библиотека EasyOCR не установлена в .ocr-env."
        }, ensure_ascii=False))
        return

    raw = _read_image_unicode(image_path)
    if raw is None:
        print(json.dumps({"ok": False, "engine": "InvalidImage", "error": "Не удалось прочитать изображение."}, ensure_ascii=False))
        return

    _, red_ch, _ = _preprocess_images(raw)
    reader = _build_easyocr_reader(dirs, ["ru"])
    result = reader.readtext(red_ch, detail=1, paragraph=False, beamWidth=5)
    lines, confs = [], []
    for item in (result or []):
        if len(item) >= 3:
            txt, sc = str(item[1]).strip(), float(item[2])
            if txt and sc >= 0.30:
                lines.append(txt)
                confs.append(sc)
    print(json.dumps({
        "ok": True,
        "engine": "EasyOCR (ru, Red-ch)",
        "text": "\n".join(lines),
        "confidence": round(sum(confs) / len(confs), 2) if confs else None,
    }, ensure_ascii=False))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--engine", choices=["hybrid", "paddleocr", "easyocr"], default="hybrid")
    parser.add_argument("--image", default="")
    args = parser.parse_args()

    try:
        if args.check:
            check_health()
            return
        dirs = configure_models_dir()
        if not args.image or not os.path.exists(args.image):
            print(json.dumps({"ok": False, "engine": "MissingFile", "error": "Файл изображения не найден."}, ensure_ascii=False))
            return
        if args.engine == "hybrid":
            run_hybrid(args.image, dirs)
        elif args.engine == "paddleocr":
            run_paddle(args.image, dirs)
        else:
            run_easyocr(args.image, dirs)
    except Exception as exc:
        print(json.dumps({
            "ok": False,
            "engine": f"{args.engine}_error",
            "error": f"Ошибка Python OCR ({args.engine}): {exc}"
        }, ensure_ascii=False))


if __name__ == "__main__":
    main()
