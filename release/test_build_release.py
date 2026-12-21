import hashlib
import re
import os
import shutil
import subprocess
import tempfile
import unittest
import zipfile
from pathlib import Path

SCRIPT = Path(__file__).with_name("build-release.ps1")
REAL_SKILL_MD = Path(__file__).parents[1] / "servicestudio-mcp-oml" / "SKILL.md"
# The placeholder build-release.ps1 replaces; keep the two patterns the same.
VERSION_PLACEHOLDER = re.compile(r"^  version: 0\.0\.0-dev(?=\r?$)", re.MULTILINE)
PWSH = shutil.which("pwsh")
# The user's and the machine's git config (signing, line endings) must not reach the test repos.
GIT_ENV = {**os.environ, "GIT_CONFIG_GLOBAL": os.devnull, "GIT_CONFIG_NOSYSTEM": "1"}
SKILL_MD = (
    "---\n"
    "name: servicestudio-mcp-oml\n"
    "metadata:\n"
    "  version: 0.0.0-dev\n"
    "---\n"
    "\n"
    "Body line one.\n"
    "Body line two.\n"
)
FILES = {
    "servicestudio-mcp-oml/SKILL.md": SKILL_MD,
    "servicestudio-mcp-oml/reference/a.md": "alpha\nbeta\n",
    "servicestudio-mcp-oml/examples/b.cs": "eSpace => {\n}\n",
    "servicestudio-mcp-oml/effectiveness.yml": "excluded: true\n",
    "servicestudio-mcp-oml/generation/gen.md": "excluded\n",
    "README.md": "outside the skill\n",
}


class SkillMdTests(unittest.TestCase):
    def frontmatter(self):
        return REAL_SKILL_MD.read_bytes().decode().split("---", 2)[1]

    def test_the_skill_keeps_the_version_placeholder_in_its_metadata(self):
        frontmatter = self.frontmatter()

        self.assertRegex(frontmatter, r"(?m)^metadata:\r?\n(  \S.*\r?\n)*  version: 0\.0\.0-dev\r?$")
        self.assertEqual(len(VERSION_PLACEHOLDER.findall(frontmatter)), 1)

    def test_the_description_fits_kiros_1024_character_cap(self):
        folded = re.search(r"(?m)^description: >-\r?\n((?:  .*\r?\n)+)", self.frontmatter()).group(1)
        description = " ".join(line.strip() for line in folded.splitlines())

        # Bytes, which are never fewer than characters, so the cap holds whichever Kiro counts.
        self.assertLessEqual(len(description.encode("utf-8")), 1024)

    def test_the_name_matches_the_folder(self):
        self.assertRegex(self.frontmatter(), rf"(?m)^name: {REAL_SKILL_MD.parent.name}\r?$")
        self.assertRegex(REAL_SKILL_MD.parent.name, r"^[a-z0-9]+(-[a-z0-9]+)*$")


@unittest.skipUnless(PWSH, "pwsh is not installed")
class BuildReleaseTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(tempfile.mkdtemp())
        self.repo = self.root / "repo"
        (self.repo / "release").mkdir(parents=True)
        shutil.copy(SCRIPT, self.repo / "release")
        self.git("init", "-q")
        self.git("config", "user.name", "test")
        self.git("config", "user.email", "test@example.com")
        # A Windows checkout: files stored as LF, written to disk as CRLF.
        self.git("config", "core.autocrlf", "true")
        for path, text in FILES.items():
            target = self.repo / path
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(text.encode())
        self.git("add", "-A")
        self.git("commit", "-q", "-m", "skill")
        self.git("tag", "v1.2.3")
        self.git("rm", "-q", "--cached", "-r", ".")
        self.git("reset", "-q", "--hard")

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def git(self, *args):
        return subprocess.run(["git", "-C", str(self.repo), *args], check=True, capture_output=True, env=GIT_ENV).stdout

    def build(self, tag, out="out"):
        return subprocess.run(
            [PWSH, "-NoProfile", "-File", str(self.repo / "release" / "build-release.ps1"), tag, str(self.root / out)],
            capture_output=True,
            text=True,
            env=GIT_ENV,
        )

    def test_entries_are_the_committed_bytes_not_the_checkout(self):
        self.assertIn(b"\r\n", (self.repo / "servicestudio-mcp-oml/reference/a.md").read_bytes())

        result = self.build("v1.2.3")

        self.assertEqual(result.returncode, 0, result.stderr)
        with zipfile.ZipFile(self.root / "out" / "servicestudio-mcp-oml-1.2.3.zip") as zip_file:
            self.assertEqual(zip_file.read("servicestudio-mcp-oml/reference/a.md"), b"alpha\nbeta\n")
            self.assertEqual(zip_file.read("servicestudio-mcp-oml/examples/b.cs"), b"eSpace => {\n}\n")

    def test_skill_md_carries_the_tag_version(self):
        self.build("v1.2.3")

        with zipfile.ZipFile(self.root / "out" / "servicestudio-mcp-oml-1.2.3.zip") as zip_file:
            skill_md = zip_file.read("servicestudio-mcp-oml/SKILL.md").decode()
        self.assertEqual(skill_md, SKILL_MD.replace("0.0.0-dev", "1.2.3"))

    def test_only_the_skill_folder_minus_exclusions_is_zipped_in_order(self):
        self.build("v1.2.3")

        with zipfile.ZipFile(self.root / "out" / "servicestudio-mcp-oml-1.2.3.zip") as zip_file:
            names = zip_file.namelist()
        self.assertEqual(
            names,
            [
                "servicestudio-mcp-oml/SKILL.md",
                "servicestudio-mcp-oml/examples/b.cs",
                "servicestudio-mcp-oml/reference/a.md",
            ],
        )

    def test_the_tag_is_released_not_later_commits(self):
        (self.repo / "servicestudio-mcp-oml/reference/a.md").write_bytes(b"later\n")
        self.git("commit", "-q", "-am", "after the tag")

        result = self.build("v1.2.3")

        self.assertEqual(result.returncode, 0, result.stderr)
        with zipfile.ZipFile(self.root / "out" / "servicestudio-mcp-oml-1.2.3.zip") as zip_file:
            self.assertEqual(zip_file.read("servicestudio-mcp-oml/reference/a.md"), b"alpha\nbeta\n")

    def test_a_skill_md_committed_with_crlf_gets_the_version(self):
        crlf = SKILL_MD.replace("\n", "\r\n").encode()
        (self.repo / "servicestudio-mcp-oml/SKILL.md").write_bytes(crlf)
        self.git("-c", "core.autocrlf=false", "commit", "-q", "-am", "crlf")
        self.git("tag", "v1.2.4")

        result = self.build("v1.2.4")

        self.assertEqual(result.returncode, 0, result.stderr)
        with zipfile.ZipFile(self.root / "out" / "servicestudio-mcp-oml-1.2.4.zip") as zip_file:
            self.assertEqual(zip_file.read("servicestudio-mcp-oml/SKILL.md"), crlf.replace(b"0.0.0-dev", b"1.2.4"))

    def test_uncommitted_edits_are_not_released(self):
        (self.repo / "servicestudio-mcp-oml/reference/a.md").write_bytes(b"edited\n")

        self.build("v1.2.3")

        with zipfile.ZipFile(self.root / "out" / "servicestudio-mcp-oml-1.2.3.zip") as zip_file:
            self.assertEqual(zip_file.read("servicestudio-mcp-oml/reference/a.md"), b"alpha\nbeta\n")

    def test_two_builds_give_the_same_bytes_and_the_sha256_file_names_them(self):
        self.build("v1.2.3", "one")
        self.build("v1.2.3", "two")

        one = (self.root / "one" / "servicestudio-mcp-oml-1.2.3.zip").read_bytes()
        two = (self.root / "two" / "servicestudio-mcp-oml-1.2.3.zip").read_bytes()
        self.assertEqual(one, two)
        with zipfile.ZipFile(self.root / "one" / "servicestudio-mcp-oml-1.2.3.zip") as zip_file:
            for info in zip_file.infolist():
                self.assertEqual(info.date_time, (1980, 1, 1, 0, 0, 0), info.filename)
        sha256_line = (self.root / "one" / "servicestudio-mcp-oml-1.2.3.zip.sha256").read_text().strip()
        self.assertEqual(sha256_line, f"{hashlib.sha256(one).hexdigest()}  servicestudio-mcp-oml-1.2.3.zip")

    def test_a_tag_not_in_vxyz_form_fails(self):
        self.git("tag", "1.2.3")

        result = self.build("1.2.3")

        self.assertEqual(result.returncode, 1)
        self.assertIn("is not vX.Y.Z", result.stderr)

    def test_a_missing_tag_fails(self):
        result = self.build("v9.9.9")

        self.assertEqual(result.returncode, 1)
        self.assertIn("does not exist", result.stderr)

    def test_a_skill_md_without_the_placeholder_fails(self):
        (self.repo / "servicestudio-mcp-oml/SKILL.md").write_bytes(SKILL_MD.replace("0.0.0-dev", "1.0.0").encode())
        self.git("commit", "-q", "-am", "no placeholder")
        self.git("tag", "v1.2.4")

        result = self.build("v1.2.4")

        self.assertEqual(result.returncode, 1)
        self.assertIn("placeholder", result.stderr)


if __name__ == "__main__":
    unittest.main()
