# SPDX-FileCopyrightText: 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
import hashlib
import os
from pathlib import Path
import unittest
from unittest.mock import patch

from scripts import release


class AutomationTests(unittest.TestCase):
    def test_every_job_has_public_gate_and_standard_runner(self):
        for workflow in Path(".github/workflows").glob("*.yml"):
            jobs = workflow.read_text().split("\njobs:\n", 1)[1]
            for line in jobs.splitlines():
                if line.startswith("  ") and not line.startswith("   ") and line.endswith(":"):
                    self.assertIn(line + "\n    if: github.event.repository.visibility == 'public'", jobs)
                if "runs-on:" in line:
                    self.assertIn(line.strip().split(": ", 1)[1], ("ubuntu-24.04", "${{ matrix.os }}"))
                if line.strip().startswith("os:"):
                    self.assertEqual(line.strip(), "os: [windows-2025, ubuntu-24.04]")

    @patch.dict(os.environ, GITHUB_SHA="abc")
    @patch.object(release, "api")
    def test_ref(self, api):
        for invalid in ("20260229", "2026011", "v1", "20261301"):
            with self.assertRaises(ValueError):
                release.verify_ref(invalid)
        for visibility in ("internal", "private", None):
            api.return_value = {"visibility": visibility}
            with self.assertRaises(ValueError):
                release.verify_ref("20260228")
        api.side_effect = [{"visibility": "public"}, {"sha": "other"}]
        with self.assertRaises(ValueError):
            release.verify_ref("20260228")

    @patch.object(release, "run", return_value=b"verified")
    def test_downloads(self, run):
        tag = "20261101"
        hashes = {p: hashlib.sha256(b"verified").hexdigest() for p in release.assets(tag)}
        pair = [dict(id=i, label=n, name=n.replace(" ", "."), state="uploaded")
                for i, n in enumerate(release.assets(tag).values())]
        release.check_downloads({"assets": pair}, tag, hashes)
        for bad in (pair[:1], pair * 2, [pair[0]] * 2, [pair[0], dict(pair[1], state="new")]):
            with self.assertRaises(ValueError):
                release.check_downloads({"assets": bad}, tag, hashes)
        run.return_value = b"modified"
        with self.assertRaises(ValueError):
            release.check_downloads({"assets": pair}, tag, hashes)
