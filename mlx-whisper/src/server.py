import asyncio
import os
import tempfile
import time
from pathlib import Path

import mlx_whisper
from fastapi import FastAPI, File, Form, HTTPException, UploadFile
from fastapi.concurrency import run_in_threadpool
from fastapi.responses import JSONResponse, PlainTextResponse

DEFAULT_MODEL = "mlx-community/whisper-large-v3-turbo"
# Sent by clients (or assumed when no language is sent) to let whisper detect
# the language itself.
AUTO_LANGUAGE = "auto"

# Requests allowed at once (the one running plus those waiting); more get 503.
MAX_PENDING = int(os.environ.get("STT_MAX_PENDING", "8"))

# MLX shares one GPU and mlx_whisper caches one model in a global, so
# transcriptions run one at a time. The lock queues them, and running in a
# thread keeps the event loop free to accept uploads and answer /ping.
_transcribe_lock = asyncio.Lock()
_pending = 0

app = FastAPI(title="whisper-openai-compat")


@app.post("/api/stt")
async def transcribe(
    file: UploadFile = File(...),
    model: str = Form(DEFAULT_MODEL),
    response_format: str = Form("json"),
    language: str = Form(None),
    prompt: str = Form(None),
    temperature: float = Form(0.0),
):
    global _pending
    if _pending >= MAX_PENDING:
        raise HTTPException(
            status_code=503,
            detail="Server busy, try again shortly",
            headers={"Retry-After": "5"},
        )

    _pending += 1
    try:
        result = await _transcribe(
            file, model, language, prompt, temperature
        )
    finally:
        _pending -= 1

    text = result["text"].strip()

    if response_format == "text":
        return PlainTextResponse(text)

    if response_format == "verbose_json":
        return JSONResponse(
            {
                "task": "transcribe",
                "language": result.get("language"),
                "duration": None,
                "text": text,
                "segments": result.get("segments", []),
            }
        )

    return JSONResponse({"text": text})


async def _transcribe(
    file: UploadFile,
    model: str,
    language: str | None,
    prompt: str | None,
    temperature: float,
) -> dict:
    suffix = Path(file.filename or "audio").suffix or ".webm"
    with tempfile.NamedTemporaryFile(suffix=suffix, delete=True) as tmp:
        tmp.write(await file.read())
        tmp.flush()

        language = (language or "").strip().lower() or AUTO_LANGUAGE
        kwargs = {"path_or_hf_repo": model, "temperature": temperature}
        if language != AUTO_LANGUAGE:
            kwargs["language"] = language
        if prompt:
            kwargs["initial_prompt"] = prompt

        async with _transcribe_lock:
            try:
                return await run_in_threadpool(
                    mlx_whisper.transcribe, tmp.name, **kwargs
                )
            except Exception as exc:
                raise HTTPException(status_code=500, detail=str(exc)) from exc


@app.get("/ping")
async def ping():
    return {"ok": True, "time": time.time(), "pending": _pending}
