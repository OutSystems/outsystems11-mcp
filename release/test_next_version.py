import re
import subprocess
import sys
import unittest
from pathlib import Path

from next_version import RANK, latest_release, next_version, pr_labels

SCRIPT = Path(__file__).with_name("next_version.py")
WORKFLOW = Path(__file__).parents[1] / ".github" / "workflows" / "require-release-label.yml"


class NextVersionTests(unittest.TestCase):
    def test_patch_bumps_patch(self):
        self.assertEqual(next_version("v2.2.0", ["patch"]), "2.2.1")

    def test_minor_bumps_minor_and_resets_patch(self):
        self.assertEqual(next_version("v2.2.3", ["minor"]), "2.3.0")

    def test_major_bumps_major_and_resets_the_rest(self):
        self.assertEqual(next_version("v2.2.3", ["major"]), "3.0.0")

    def test_several_labels_take_the_strongest(self):
        self.assertEqual(next_version("v2.2.0", ["patch", "minor"]), "2.3.0")
        self.assertEqual(next_version("v2.2.0", ["major", "patch"]), "3.0.0")
        self.assertEqual(next_version("v2.2.0", ["minor", "patch"]), "2.3.0")

    def test_skip_release_alone_gives_none(self):
        self.assertIsNone(next_version("v2.2.0", ["skip-release"]))

    def test_skip_release_with_patch_gives_patch(self):
        self.assertEqual(next_version("v2.2.0", ["skip-release", "patch"]), "2.2.1")

    def test_other_labels_are_ignored(self):
        self.assertIsNone(next_version("v2.2.0", ["chore"]))
        self.assertEqual(next_version("v2.2.0", ["chore", "patch"]), "2.2.1")

    def test_labels_are_case_insensitive(self):
        self.assertEqual(next_version("v2.2.0", ["Minor"]), "2.3.0")

    def test_no_labels_gives_none(self):
        self.assertIsNone(next_version("v2.2.0", []))

    def test_a_missing_or_foreign_tag_raises(self):
        for tag in (None, "", "2.2.0", "contract-3", "v2.2", "v2.2.0-rc1"):
            with self.subTest(tag=tag), self.assertRaises(ValueError):
                next_version(tag, ["patch"])

    def test_the_labels_the_pr_check_requires_are_the_ones_it_reads(self):
        labels = re.search(r'^\s*labels: "([^"]*)"', WORKFLOW.read_text(), re.MULTILINE).group(1)

        self.assertEqual({label.strip() for label in labels.split(",")}, {*RANK, "skip-release"})


class LatestReleaseTests(unittest.TestCase):
    def test_picks_the_highest_version_not_the_last_by_name(self):
        self.assertEqual(latest_release(["v1.9.0\n", "v1.10.0\n", "v1.2.0\n"]), "v1.10.0")

    def test_ignores_tags_that_are_not_releases(self):
        self.assertEqual(latest_release(["v1.10.0-rc1", "contract-3", "v2", "2.0.0", "v1.0.0"]), "v1.0.0")

    def test_no_release_tag_gives_none(self):
        self.assertIsNone(latest_release(["contract-3", ""]))
        self.assertIsNone(latest_release([]))


class PrLabelsTests(unittest.TestCase):
    def test_reads_the_number_then_the_labels(self):
        self.assertEqual(pr_labels(["12\tminor\tdocs\n", "13\n"]), {"12": ["minor", "docs"], "13": []})

    def test_a_pr_listed_twice_counts_once(self):
        self.assertEqual(pr_labels(["12\tpatch\n", "12\tpatch\n"]), {"12": ["patch"]})

    def test_crlf_and_blank_lines_are_ignored(self):
        self.assertEqual(pr_labels(["12\tmajor\r\n", "\n"]), {"12": ["major"]})


class CommandLineTests(unittest.TestCase):
    def run_script(self, *args, stdin=""):
        return subprocess.run(
            [sys.executable, "-I", str(SCRIPT), *args], input=stdin, capture_output=True, text=True)

    def test_latest_prints_the_highest_release_tag(self):
        result = self.run_script("latest", stdin="v1.9.0\nv1.10.0\ncontract-3\n")

        self.assertEqual((result.returncode, result.stdout), (0, "v1.10.0\n"))

    def test_latest_prints_an_empty_line_without_a_release_tag(self):
        result = self.run_script("latest", stdin="contract-3\n")

        self.assertEqual((result.returncode, result.stdout), (0, "\n"))

    def test_next_prints_the_version_the_strongest_label_asks_for(self):
        result = self.run_script("next", "v2.2.0", stdin="12\tpatch\n13\tchore\tminor\n")

        self.assertEqual((result.returncode, result.stdout), (0, "2.3.0\n"))
        self.assertIn("#13: chore minor", result.stderr)

    def test_next_prints_an_empty_line_when_no_release_is_due(self):
        result = self.run_script("next", "v2.2.0", stdin="12\tskip-release\n")

        self.assertEqual((result.returncode, result.stdout), (0, "\n"))

    def test_next_warns_about_a_pr_without_labels(self):
        result = self.run_script("next", "v2.2.0", stdin="12\n13\tpatch\n")

        self.assertEqual(result.stdout, "2.2.1\n")
        self.assertIn("::warning::#12 was merged without labels", result.stderr)

    def test_next_with_a_foreign_tag_fails_with_a_message(self):
        result = self.run_script("next", "", stdin="12\tmajor\n")

        self.assertNotEqual(result.returncode, 0)
        self.assertIn("is not a vX.Y.Z release tag", result.stderr)

    def test_unknown_arguments_fail_with_usage(self):
        for args in ((), ("v2.2.0", "patch"), ("next",), ("latest", "extra")):
            with self.subTest(args=args):
                result = self.run_script(*args)

                self.assertNotEqual(result.returncode, 0)
                self.assertIn("usage:", result.stderr)


if __name__ == "__main__":
    unittest.main()
