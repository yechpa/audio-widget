import sys
import unittest
from pathlib import Path


if __name__ == "__main__":
    tests_dir = Path(__file__).resolve().parent
    sys.path.insert(0, str(tests_dir.parent))
    suite = unittest.defaultTestLoader.discover(str(tests_dir))
    result = unittest.TextTestRunner(verbosity=2).run(suite)
    sys.exit(0 if result.wasSuccessful() else 1)
