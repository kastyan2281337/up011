@echo off
setlocal
set OCR_ENV=%~dp0.ocr-env
set TEMP=%OCR_ENV%\tmp
set TMP=%OCR_ENV%\tmp
set PIP_CACHE_DIR=%OCR_ENV%\pip-cache
set EASYOCR_MODULE_PATH=%OCR_ENV%\models\easyocr
set TORCH_HOME=%OCR_ENV%\models\torch
set PADDLE_HOME=%OCR_ENV%\models\paddleocr
set PADDLEX_HOME=%OCR_ENV%\models\paddleocr

if not exist "%OCR_ENV%\tmp" mkdir "%OCR_ENV%\tmp"
if not exist "%OCR_ENV%\pip-cache" mkdir "%OCR_ENV%\pip-cache"
if not exist "%OCR_ENV%\models\easyocr" mkdir "%OCR_ENV%\models\easyocr"
if not exist "%OCR_ENV%\models\paddleocr" mkdir "%OCR_ENV%\models\paddleocr"
if not exist "%OCR_ENV%\models\torch" mkdir "%OCR_ENV%\models\torch"

if not exist "%OCR_ENV%\Scripts\python.exe" (
  echo [*] Creating Python venv on drive D: %OCR_ENV% ...
  python -m venv "%OCR_ENV%"
)

echo [*] Installing EasyOCR and RapidOCR/PaddleOCR strictly into %OCR_ENV% (drive D:)...
"%OCR_ENV%\Scripts\pip.exe" install --upgrade pip
"%OCR_ENV%\Scripts\pip.exe" install easyocr rapidocr-onnxruntime

echo.
echo [*] Optional: trying full PaddleOCR (if compatible with Python 3.12)...
"%OCR_ENV%\Scripts\pip.exe" install paddleocr paddlepaddle

echo.
echo [OK] Installation finished on drive D: (%OCR_ENV%).
echo Restart debugging in Visual Studio (Shift+F5 -> F5) and test on /applicant/ocr!
pause
