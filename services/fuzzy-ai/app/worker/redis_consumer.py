import asyncio
import contextlib
import logging
from pathlib import Path
from typing import Awaitable, Callable

from app.config import Settings
from app.parser.decompressor import DemoFileError
from app.parser.demo_extractor import extract_match_from_demo
from app.schemas import DemoParseQueueMessage, IngestCallbackRequest, ReplayStatus
from app.worker.callback_client import send_ingest_callback

logger = logging.getLogger(__name__)

ExtractorFn = Callable[[str, object], IngestCallbackRequest]
SenderFn = Callable[[IngestCallbackRequest, Settings], Awaitable[object]]


async def process_queue_message(
    raw_json: str | bytes,
    settings: Settings,
    extractor: Callable[..., IngestCallbackRequest] = extract_match_from_demo,
    sender: SenderFn = send_ingest_callback,
) -> IngestCallbackRequest:
    """przetwarza pojedyncze zadanie z kolejki queue:demo_parse i odsyla callback."""
    text = raw_json.decode("utf-8") if isinstance(raw_json, bytes) else raw_json
    message = DemoParseQueueMessage.model_validate_json(text)

    try:
        extractor_kwargs: dict[str, object] = {"job_id": message.job_id}
        if message.match_id is not None:
            extractor_kwargs["explicit_match_id"] = message.match_id
        if message.played_at_utc is not None:
            extractor_kwargs["explicit_played_at_utc"] = message.played_at_utc

        callback_payload = await asyncio.to_thread(
            extractor,
            message.temp_file_path,
            **extractor_kwargs,
        )
    except DemoFileError as exc:
        callback_payload = IngestCallbackRequest(
            job_id=message.job_id,
            match_id=f"FAILED-{message.job_id}",
            map_name="unknown",
            score_team_a=0,
            score_team_b=0,
            replay_status=ReplayStatus.FAILED,
            error_message=str(exc)[:1000],
            players=[],
        )

    result = await sender(callback_payload, settings)
    if result is not None:
        _cleanup_temp_demo(message.temp_file_path, settings.demo_temp_dir)

    return callback_payload


def _cleanup_temp_demo(file_path: str, allowed_temp_dir: str) -> None:
    try:
        target = Path(file_path).resolve()
        root = Path(allowed_temp_dir).resolve()
        if target.is_relative_to(root) and target.is_file():
            target.unlink(missing_ok=True)
    except Exception:
        pass


class RedisDemoWorker:
    """lekki worker w tle nasluchujacy kolejki Redis BLPOP."""

    def __init__(self, settings: Settings) -> None:
        self._settings = settings
        self._stop_event = asyncio.Event()
        self._task: asyncio.Task[None] | None = None
        self.processed_count = 0
        self.last_error: str | None = None

    @property
    def is_running(self) -> bool:
        return self._task is not None and not self._task.done()

    async def start(self) -> None:
        if not self._settings.enable_redis_worker or self.is_running:
            return
        self._stop_event.clear()
        self._task = asyncio.create_task(self._run_loop(), name="redis-demo-worker")

    async def stop(self) -> None:
        self._stop_event.set()
        if self._task is not None:
            self._task.cancel()
            with contextlib.suppress(asyncio.CancelledError):
                await self._task
            self._task = None

    async def _run_loop(self) -> None:
        try:
            import redis.asyncio as aioredis
        except ImportError:
            logger.warning("Brak paczki redis - worker kolejki w tle zostal wylaczony.")
            return

        client = aioredis.from_url(self._settings.redis_url, decode_responses=True)
        try:
            while not self._stop_event.is_set():
                try:
                    item = await client.blpop(
                        self._settings.demo_parse_queue,
                        timeout=self._settings.worker_poll_timeout_seconds,
                    )
                    if not item:
                        continue

                    _, raw_payload = item
                    await process_queue_message(raw_payload, self._settings)
                    self.processed_count += 1
                    self.last_error = None
                except asyncio.CancelledError:
                    raise
                except Exception as exc:
                    self.last_error = str(exc)
                    logger.warning("Blad workera Redis: %s", exc)
                    await asyncio.sleep(2.0)
        finally:
            await client.aclose()
