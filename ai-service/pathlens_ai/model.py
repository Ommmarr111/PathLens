"""What the service needs from a language model. The real one is added in AI-5, once AI-2 is decided."""
from typing import Protocol


class Model(Protocol):
    # Provider's exact model name and version; becomes analyzer.model.
    name: str

    def complete(self, system: str, user: str) -> str:
        """The raw text of one answer. Raises a ModelError if the provider gives none."""


class ModelError(Exception):
    """The provider answered with an error."""


class ModelUnavailable(ModelError):
    """The provider could not be reached."""


class ModelTimeout(ModelError):
    """The provider did not answer in time."""


def configured_model() -> Model | None:
    return None
