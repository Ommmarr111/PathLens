"""What the service needs from a language model, and the errors it may raise."""
from typing import Protocol


class Model(Protocol):
    # Provider's exact model name and version; becomes analyzer.model.
    name: str

    def complete(self, system: str, user: str) -> str:
        """The raw text of one answer. Raises a ModelError if the provider gives none."""


class ModelError(Exception):
    """The provider answered with an error. status: its HTTP status, if there was one."""

    def __init__(self, message="", status=None):
        super().__init__(message)
        self.status = status


class ModelUnavailable(ModelError):
    """The provider could not be reached, or says that it is overloaded."""


class ModelTimeout(ModelError):
    """The provider did not answer in time."""


class ModelRateLimited(ModelError):
    """The provider refused the call because of a rate limit or quota."""
