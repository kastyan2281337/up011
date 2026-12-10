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
set HF_HOME=%OCR_ENV%\models\hf
set OCR_MODELS_DIR=%OCR_ENV%\models

if not exist "%OCR_ENV%\tmp" mkdir "%OCR_ENV%\tmp"
if not exist "%OCR_ENV%\pip-cache" mkdir "%OCR_ENV%\pip-cache"
if not exist "%OCR_ENV%\models\easyocr" mkdir "%OCR_ENV%\models\easyocr"
if not exist "%OCR_ENV%\models\paddleocr" mkdir "%OCR_ENV%\models\paddleocr"
if not exist "%OCR_ENV%\models\torch" mkdir "%OCR_ENV%\models\torch"
if not exist "%OCR_ENV%\models\hf" mkdir "%OCR_ENV%\models\hf"

if not exist "%OCR_ENV%\Scripts\python.exe" (
  echo [*] Creating Python venv on drive D: %OCR_ENV% ...
  python -m venv "%OCR_ENV%"
)

for /d %%i in ("%OCR_ENV%\Lib\site-packages\~*") do rd /s /q "%%i"
"%OCR_ENV%\Scripts\python.exe" -m pip --version >nul 2>&1
if errorlevel 1 (
  echo [*] Restoring pip inside %OCR_ENV% ...
  "%OCR_ENV%\Scripts\python.exe" -m ensurepip --upgrade
)

echo [*] Installing EasyOCR and RapidOCR (with Cyrillic support) on drive D: (%OCR_ENV%)...
"%OCR_ENV%\Scripts\python.exe" -m pip install --upgrade pip
"%OCR_ENV%\Scripts\python.exe" -m pip install easyocr rapidocr onnxruntime

echo.
echo [*] Pre-downloading Russian/Cyrillic AI models onto drive D: (%OCR_MODELS_DIR%)...
"%OCR_ENV%\Scripts\python.exe" -c "import easyocr; easyocr.Reader(['ru','en'], gpu=False, verbose=True, model_storage_directory=r'%OCR_ENV%\models\easyocr', user_network_directory=r'%OCR_ENV%\models\easyocr')"
"%OCR_ENV%\Scripts\python.exe" -c "from rapidocr import EngineType, LangRec, RapidOCR; RapidOCR(params={'Det.engine_type': EngineType.ONNXRUNTIME, 'Rec.engine_type': EngineType.ONNXRUNTIME, 'Rec.lang_type': LangRec.CYRILLIC})"

echo.
echo [OK] Installation finished on drive D: (%OCR_ENV%).
echo Restart debugging in Visual Studio (Shift+F5, then F5) and test on /applicant/ocr!
pause
