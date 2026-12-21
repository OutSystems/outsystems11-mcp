import os
import shutil
import subprocess
import tempfile
import unittest
import zipfile
from pathlib import Path

PROJECT = Path(__file__).with_name("McpSkill.csproj")
DOTNET = shutil.which("dotnet")
ZIP_BYTES = b"PK\x05\x06" + b"\x00" * 18
# MSBuild reads environment variables as properties, so a VERSION set by the release job
# would stand in for the -p:Version each test passes or leaves out.
PACK_ENV = {name: value for name, value in os.environ.items() if name.upper() not in {"VERSION", "SKILLZIP"}}


@unittest.skipUnless(DOTNET, "dotnet is not installed")
class McpSkillPackTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(tempfile.mkdtemp())
        # A copy keeps obj/ and bin/ out of release/.
        self.project = self.root / "project" / PROJECT.name
        self.project.parent.mkdir()
        shutil.copy(PROJECT, self.project)
        self.zips = self.root / "zips"
        self.zips.mkdir()
        self.out = self.root / "out"

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def zip_for(self, version):
        path = self.zips / f"servicestudio-mcp-oml-{version}.zip"
        path.write_bytes(ZIP_BYTES)
        return path

    def pack(self, *properties, cwd=None):
        return subprocess.run(
            [DOTNET, "pack", str(self.project), "-nologo", "-o", str(self.out), *properties],
            cwd=cwd,
            capture_output=True,
            text=True,
            env={**PACK_ENV, "DOTNET_CLI_TELEMETRY_OPTOUT": "1", "DOTNET_NOLOGO": "1"},
        )

    def test_the_package_holds_exactly_the_zip_under_tools(self):
        skill_zip = self.zip_for("1.2.3")

        result = self.pack("-p:Version=1.2.3", f"-p:SkillZip={skill_zip}")

        self.assertEqual(result.returncode, 0, result.stdout)
        with zipfile.ZipFile(self.out / "OutSystems.ServiceStudio.McpSkill.1.2.3.nupkg") as package:
            tools = [name for name in package.namelist() if name.startswith("tools/")]
            self.assertEqual(tools, ["tools/servicestudio-mcp-oml-1.2.3.zip"])
            self.assertEqual(package.read(tools[0]), ZIP_BYTES)

    def test_a_relative_zip_is_found_from_where_pack_runs(self):
        self.zip_for("1.2.3")

        result = self.pack("-p:Version=1.2.3", "-p:SkillZip=zips/servicestudio-mcp-oml-1.2.3.zip", cwd=self.root)

        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertTrue((self.out / "OutSystems.ServiceStudio.McpSkill.1.2.3.nupkg").exists())

    def test_a_pack_without_a_version_fails(self):
        result = self.pack(f"-p:SkillZip={self.zip_for('1.2.3')}")

        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Pass the release version with -p:Version=X.Y.Z.", result.stdout)

    def test_a_missing_zip_fails(self):
        result = self.pack("-p:Version=1.2.3", f"-p:SkillZip={self.zips / 'servicestudio-mcp-oml-1.2.3.zip'}")

        self.assertNotEqual(result.returncode, 0)
        self.assertIn("SkillZip must name the zip built by build-release.ps1.", result.stdout)

    def test_a_zip_of_another_version_fails(self):
        result = self.pack("-p:Version=1.2.4", f"-p:SkillZip={self.zip_for('1.2.3')}")

        self.assertNotEqual(result.returncode, 0)
        self.assertIn("SkillZip must be servicestudio-mcp-oml-1.2.4.zip", result.stdout)


if __name__ == "__main__":
    unittest.main()
