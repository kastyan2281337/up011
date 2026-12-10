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


def check_health():
    has_paddle = importlib.util.find_spec("paddleocr") is not None or importlib.util.find_spec("rapidocr_onnxruntime") is not None
    has_easy = importlib.util.find_spec("easyocr") is not None
    print(json.dumps({
        "ok": True,
        "paddle": has_paddle,
        "easyocr": has_easy
    }, ensure_ascii=False))


def run_paddle(image_path: str):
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
            "engine": "PaddleOCR",
            "text": "\n".join(lines),
            "confidence": avg_conf
        }, ensure_ascii=False))
        return

    if importlib.util.find_spec("rapidocr_onnxruntime") is not None:
        from rapidocr_onnxruntime import RapidOCR
        ocr = RapidOCR()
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
            "engine": "RapidOCR (PaddleOCR ONNX)",
            "text": "\n".join(lines),
            "confidence": avg_conf
        }, ensure_ascii=False))
        return

    print(json.dumps({
        "ok": False,
        "engine": "PaddleOcrUnavailable",
        "error": "Библиотека PaddleOCR не установлена в Python. Выполните в терминале: pip install paddleocr paddlepaddle (или лёгкий аналог: pip install rapidocr-onnxruntime)."
    }, ensure_ascii=False))


def run_easyocr(image_path: str):
    if importlib.util.find_spec("easyocr") is None:
        print(json.dumps({
            "ok": False,
            "engine": "EasyOcrUnavailable",
            "error": "Библиотека EasyOCR не установлена в Python. Выполните в терминале: pip install easyocr"
        }, ensure_ascii=False))
        return

    import easyocr
    reader = easyocr.Reader(["ru", "en"], gpu=False, verbose=False)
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
        "engine": "EasyOCR",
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
        if not args.image or not os.path.exists(args.image):
            print(json.dumps({"ok": False, "engine": "MissingFile", "error": "Файл изображения не найден."}, ensure_ascii=False))
            return
        if args.engine == "paddleocr":
            run_paddle(args.image)
        else:
            run_easyocr(args.image)
    except Exception as exc:
        print(json.dumps({
            "ok": False,
            "engine": f"{args.engine}_error",
            "error": f"Ошибка Python OCR ({args.engine}): {exc}"
        }, ensure_ascii=False))


if __name__ == "__main__":
    main()
