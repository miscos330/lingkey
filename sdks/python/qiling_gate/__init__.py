"""Deprecated: the project was renamed to LingKey. Use ``import lingkey`` instead."""
import warnings

from lingkey import *  # noqa: F401,F403
from lingkey import __all__  # noqa: F401

warnings.warn("The 'qiling_gate' package is deprecated; import 'lingkey' instead.", DeprecationWarning, stacklevel=2)
