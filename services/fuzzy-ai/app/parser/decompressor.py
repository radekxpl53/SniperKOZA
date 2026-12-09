import bz2
import hashlib
import shutil
import tempfile
from pathlib import Path

CHUNK_SIZE = 1024 * 1024


class DemoFileError(Exception):
    """blad walidacji lub rozpakowania pliku powtorki."""


def validate_demo_file(raw_path: str) -> Path:
    """sprawdza czy plik istnieje, ma poprawny rozmiar i rozszerzenie .dem lub .dem.bz2."""
    if not raw_path or not raw_path.strip():
        raise DemoFileError("Sciezka do pliku demo jest pusta.")

    path = Path(raw_path.strip())
    if not path.exists() or not path.is_file():
        raise DemoFileError(f"Plik demo nie istnieje: {path}")

    lower_name = path.name.lower()
    if not (lower_name.endswith(".dem") or lower_name.endswith(".dem.bz2")):
        raise DemoFileError(f"Nieobslugiwane rozszerzenie pliku: {path.name}")

    if path.stat().st_size == 0:
        raise DemoFileError("Plik demo jest pusty (0 bajtow).")

    return path


def compute_file_match_id(path: Path) -> str:
    """wylicza krotkie, powtarzalne ID meczu na podstawie hasha pliku demo."""
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        while chunk := handle.read(CHUNK_SIZE):
            digest.update(chunk)
    return f"DEM-{digest.hexdigest()[:16].upper()}"


def prepare_dem_file(source_path: Path) -> tuple[Path, bool]:
    """rozpakowuje strumieniowo .dem.bz2 do pliku tymczasowego lub zwraca gotowy .dem."""
    if not source_path.name.lower().endswith(".dem.bz2"):
        return source_path, False

    tmp = tempfile.NamedTemporaryFile(prefix="sniperkoza_", suffix=".dem", delete=False)
    tmp_path = Path(tmp.name)
    tmp.close()

    try:
        with bz2.BZ2File(source_path, "rb") as src, tmp_path.open("wb") as dst:
            shutil.copyfileobj(src, dst, length=CHUNK_SIZE)
    except Exception as exc:
        tmp_path.unlink(missing_ok=True)
        raise DemoFileError(f"Nie udalo sie rozpakowac archiwum .dem.bz2: {exc}") from exc

    if tmp_path.stat().st_size == 0:
        tmp_path.unlink(missing_ok=True)
        raise DemoFileError("Rozpakowany plik .dem jest pusty.")

    return tmp_path, True
