import asyncio
import logging

import httpx

from app.config import Settings
from app.schemas import IngestCallbackRequest, IngestCallbackResponse

logger = logging.getLogger(__name__)


async def send_ingest_callback(
    payload: IngestCallbackRequest,
    settings: Settings,
    client: httpx.AsyncClient | None = None,
) -> IngestCallbackResponse | None:
    """wysyla wynik parsowania meczu do backendu .NET z krotkim retry."""
    body = payload.model_dump(by_alias=True, mode="json")
    delays = (0.5, 1.5, 0.0)

    owns_client = client is None
    active_client = client or httpx.AsyncClient(timeout=settings.callback_timeout_seconds)

    try:
        for attempt, delay in enumerate(delays, start=1):
            try:
                response = await active_client.post(settings.backend_callback_url, json=body)
                if response.status_code < 500:
                    response.raise_for_status()
                    return IngestCallbackResponse.model_validate(response.json())

                logger.warning(
                    "Backend zwrocil %s przy probie %s dla meczu %s.",
                    response.status_code,
                    attempt,
                    payload.match_id,
                )
            except httpx.HTTPError as exc:
                logger.warning(
                    "Blad HTTP przy wysylce callbacka (proba %s, mecz %s): %s",
                    attempt,
                    payload.match_id,
                    exc,
                )

            if delay > 0:
                await asyncio.sleep(delay)
    finally:
        if owns_client:
            await active_client.aclose()

    return None
