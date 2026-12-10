import argparse
import importlib.util
import json
import os
import sys

# Ensure UTF-8 stdout/stderr on Windows
if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")
if hasattr(sys.stderr, "reconfigure"):
    sys.stderr.reconfigure(encoding="utf-8")


def configure_models_dir():
    models_dir = os.environ.get("OCR_MODELS_DIR", "").strip()
    if not models_dir:
        return None

    easy_dir = os.path.join(models_dir, "easyocr")
    paddle_dir = os.path.join(models_dir, "paddleocr")
    torch_dir = os.path.join(models_dir, "torch")
    hf_dir = os.path.join(models_dir, "hf")
    tmp_dir = os.path.join(os.path.dirname(models_dir), "tmp")
    for d in (easy_dir, paddle_dir, torch_dir, hf_dir, tmp_dir):
        os.makedirs(d, exist_ok=True)

    # Redirect model downloads/caches and temp files away from C:\Users\<user> to D:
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
        "easyocr": easy_dir,
        "paddle": paddle_dir,
        "torch": torch_dir,
        "tmp": tmp_dir,
    }


def has_cyrillic_paddle_backend(models_dir: str | None = None) -> bool:
    if importlib.util.find_spec("paddleocr") is not None:
        return True
    if importlib.util.find_spec("rapidocr") is not None:
        return True
    if models_dir:
        custom_rec = os.path.join(models_dir, "paddleocr", "cyrillic_rec.onnx")
        custom_dict = os.path.join(models_dir, "paddleocr", "cyrillic_dict.txt")
        if os.path.exists(custom_rec) and os.path.exists(custom_dict):
            return True
    return False


def check_health():
    dirs = configure_models_dir()
    models_root = os.path.dirname(dirs["paddle"]) if dirs else os.environ.get("OCR_MODELS_DIR", "").strip()
    has_paddle = has_cyrillic_paddle_backend(models_root or None)
    has_easy = importlib.util.find_spec("easyocr") is not None
    print(json.dumps({
        "ok": True,
        "paddle": has_paddle,
        "easyocr": has_easy
    }, ensure_ascii=False))


def run_paddle(image_path: str, dirs):
    if importlib.util.find_spec("paddleocr") is not None:
        from paddleocr import PaddleOCR
        ocr = PaddleOCR(use_angle_cls=True, lang="ru", show_log=False)
        result = ocr.ocr(image_path, cls=True)
        lines = []
        confs = []
        for page in (result or []):
            if not page:
                continue
            for item in page:
                if len(item) >= 2 and isinstance(item[1], (list, tuple)):
                    txt, conf = item[1][0], float(item[1][1])
                    if txt:
                        lines.append(str(txt))
                        confs.append(conf)
        avg_conf = round(sum(confs) / len(confs), 2) if confs else None
        print(json.dumps({
            "ok": True,
            "engine": "PaddleOCR (ru)",
            "text": "\n".join(lines),
            "confidence": avg_conf
        }, ensure_ascii=False))
        return

    if importlib.util.find_spec("rapidocr") is not None:
        from rapidocr import EngineType, LangRec, RapidOCR
        ocr = RapidOCR(
            params={
                "Det.engine_type": EngineType.ONNXRUNTIME,
                "Rec.engine_type": EngineType.ONNXRUNTIME,
                "Rec.lang_type": LangRec.CYRILLIC,
            }
        )
        result = ocr(image_path)
        lines = []
        confs = []
        if hasattr(result, "txts") and result.txts:
            scores = list(result.scores) if getattr(result, "scores", None) else []
            for idx, txt in enumerate(result.txts):
                if txt:
                    lines.append(str(txt))
                    if idx < len(scores):
                        confs.append(float(scores[idx]))
        elif isinstance(result, tuple) and result[0]:
            for item in result[0]:
                if len(item) >= 3:
                    lines.append(str(item[1]))
                    confs.append(float(item[2]))
        avg_conf = round(sum(confs) / len(confs), 2) if confs else None
        print(json.dumps({
            "ok": True,
            "engine": "RapidOCR (Cyrillic ONNX)",
            "text": "\n".join(lines),
            "confidence": avg_conf
        }, ensure_ascii=False))
        return

    if dirs:
        custom_rec = os.path.join(dirs["paddle"], "cyrillic_rec.onnx")
        custom_dict = os.path.join(dirs["paddle"], "cyrillic_dict.txt")
        if os.path.exists(custom_rec) and os.path.exists(custom_dict) and importlib.util.find_spec("rapidocr_onnxruntime") is not None:
            from rapidocr_onnxruntime import RapidOCR
            ocr = RapidOCR(rec_model_path=custom_rec, rec_keys_path=custom_dict)
            result, _ = ocr(image_path)
            lines = []
            confs = []
            for item in (result or []):
                if len(item) >= 3:
                    lines.append(str(item[1]))
                    confs.append(float(item[2]))
            avg_conf = round(sum(confs) / len(confs), 2) if confs else None
            print(json.dumps({
                "ok": True,
                "engine": "RapidOCR (Cyrillic ONNX)",
                "text": "\n".join(lines),
                "confidence": avg_conf
            }, ensure_ascii=False))
            return

    if importlib.util.find_spec("rapidocr_onnxruntime") is not None:
        print(json.dumps({
            "ok": False,
            "engine": "PaddleOcrNoCyrillic",
            "error": "В установленном rapidocr_onnxruntime встроена только китайско-английская модель (ch_PP-OCRv4), она заменяет кириллицу на латиницу. Выберите движок EasyOCR (ru+en) либо запустите обновлённый install-ocr-on-d.bat для установки rapidocr с поддержкой кириллицы."
        }, ensure_ascii=False))
        return

    print(json.dumps({
        "ok": False,
        "engine": "PaddleOcrUnavailable",
        "error": "Библиотека PaddleOCR / RapidOCR (Cyrillic) не установлена в .ocr-env на диске D:. Запустите install-ocr-on-d.bat."
    }, ensure_ascii=False))


def run_easyocr(image_path: str, dirs):
    if importlib.util.find_spec("easyocr") is None:
        print(json.dumps({
            "ok": False,
            "engine": "EasyOcrUnavailable",
            "error": "Библиотека EasyOCR не установлена в .ocr-env на диске D:. Запустите install-ocr-on-d.bat."
        }, ensure_ascii=False))
        return

    import easyocr
    model_dir = dirs["easyocr"] if dirs else None
    reader = easyocr.Reader(
        ["ru", "en"],
        gpu=False,
        verbose=False,
        model_storage_directory=model_dir,
        user_network_directory=model_dir
    )
    result = reader.readtext(image_path, detail=1, paragraph=False)
    lines = []
    confs = []
    for item in (result or []):
        if len(item) >= 3:
            lines.append(str(item[1]))
            confs.append(float(item[2]))
    avg_conf = round(sum(confs) / len(confs), 2) if confs else None
    print(json.dumps({
        "ok": True,
        "engine": "EasyOCR (ru+en)",
        "text": "\n".join(lines),
        "confidence": avg_conf
    }, ensure_ascii=False))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--engine", choices=["paddleocr", "easyocr"], default="paddleocr")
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
        if args.engine == "paddleocr":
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
