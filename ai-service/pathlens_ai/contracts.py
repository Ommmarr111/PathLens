"""The checks of scripts/ai_contracts.py, reused as they are, so the service and the evaluation agree on what is valid."""
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[2] / "scripts"))

from ai_contracts import bundle_errors, result_errors  # noqa: E402

__all__ = ["bundle_errors", "result_errors"]
