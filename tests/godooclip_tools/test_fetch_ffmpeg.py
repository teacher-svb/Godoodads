"""Tests for addons/godooclip/tools/fetch_ffmpeg.py (brief godooclip §4.5), without the network.

Run: python3 -m unittest discover -s tests/godooclip_tools
"""
import hashlib
import io
import importlib.util
import os
import tarfile
import tempfile
import unittest
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
spec = importlib.util.spec_from_file_location(
    "fetch_ffmpeg", os.path.join(ROOT, "addons", "godooclip", "tools", "fetch_ffmpeg.py"))
fetch_ffmpeg = importlib.util.module_from_spec(spec)
spec.loader.exec_module(fetch_ffmpeg)

TOP = "godooclip-ffmpeg-test-linux64/"


def make_tar(path, files):
    with tarfile.open(path, "w:xz") as t:
        for name, data in files.items():
            info = tarfile.TarInfo(TOP + name)
            info.size = len(data)
            t.addfile(info, io.BytesIO(data))


def make_zip(path, files):
    with zipfile.ZipFile(path, "w") as z:
        for name, data in files.items():
            z.writestr(TOP + name, data)


def sha(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


class FetchTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.dir = self.tmp.name
        self.saved = dict(fetch_ffmpeg.BUILDS)

    def tearDown(self):
        fetch_ffmpeg.BUILDS.clear()
        fetch_ffmpeg.BUILDS.update(self.saved)
        self.tmp.cleanup()

    def pin(self, platform, archive, binary):
        fetch_ffmpeg.BUILDS[platform] = (os.path.basename(archive), sha(archive), binary)

    def test_installs_binary_licence_and_notice(self):
        archive = os.path.join(self.dir, "linux.tar.xz")
        make_tar(archive, {"bin/ffmpeg": b"elf", "bin/ffprobe": b"no", "LICENSE.txt": b"LGPL", "NOTICE.txt": b"notice", "doc/x.html": b"no"})
        self.pin("linux64", archive, "ffmpeg")
        dest = os.path.join(self.dir, "out")
        fetch_ffmpeg.main(["linux64", "--dest", dest, "--archive", archive])
        self.assertEqual(sorted(os.listdir(os.path.join(dest, "linux64"))), ["LICENSE.txt", "NOTICE.txt", "ffmpeg"])
        with open(os.path.join(dest, "linux64", "NOTICE.txt"), encoding="utf-8") as f:
            self.assertEqual(f.read(), "notice")  # the archive's own notice, not one written by the script
        self.assertTrue(os.path.exists(os.path.join(dest, ".gdignore")))
        with open(os.path.join(dest, ".gitignore"), encoding="utf-8") as f:
            self.assertEqual(f.read(), "*\n")
        if os.name != "nt":
            self.assertTrue(os.access(os.path.join(dest, "linux64", "ffmpeg"), os.X_OK))

    def test_unchecked_local_builds_skip_the_pin(self):
        archive = os.path.join(self.dir, "local.tar.xz")
        make_tar(archive, {"bin/ffmpeg": b"local", "LICENSE.txt": b"LGPL", "NOTICE.txt": b"n"})
        fetch_ffmpeg.BUILDS["linux64"] = ("x.tar.xz", "0" * 64, "ffmpeg")
        dest = os.path.join(self.dir, "out")
        fetch_ffmpeg.mark_folder(dest)
        fetch_ffmpeg.fetch("linux64", dest, archive, check=False)
        with open(os.path.join(dest, "linux64", "ffmpeg"), "rb") as f:
            self.assertEqual(f.read(), b"local")

    def test_zip_archives_work_too(self):
        archive = os.path.join(self.dir, "win.zip")
        make_zip(archive, {"bin/ffmpeg.exe": b"pe", "LICENSE.txt": b"LGPL", "NOTICE.txt": b"n"})
        self.pin("win64", archive, "ffmpeg.exe")
        dest = os.path.join(self.dir, "out")
        fetch_ffmpeg.main(["win64", "--dest", dest, "--archive", archive])
        with open(os.path.join(dest, "win64", "ffmpeg.exe"), "rb") as f:
            self.assertEqual(f.read(), b"pe")

    def test_a_wrong_checksum_installs_nothing(self):
        archive = os.path.join(self.dir, "linux.tar.xz")
        make_tar(archive, {"bin/ffmpeg": b"elf", "LICENSE.txt": b"LGPL", "NOTICE.txt": b"n"})
        fetch_ffmpeg.BUILDS["linux64"] = (os.path.basename(archive), "0" * 64, "ffmpeg")
        dest = os.path.join(self.dir, "out")
        with self.assertRaises(SystemExit) as raised:
            fetch_ffmpeg.main(["linux64", "--dest", dest, "--archive", archive])
        self.assertIn("checksum mismatch", str(raised.exception))
        self.assertEqual(sorted(os.listdir(dest)), [".gdignore", ".gitignore"])

    def test_an_archive_without_the_licence_is_refused(self):
        archive = os.path.join(self.dir, "linux.tar.xz")
        make_tar(archive, {"bin/ffmpeg": b"elf", "NOTICE.txt": b"n"})
        self.pin("linux64", archive, "ffmpeg")
        dest = os.path.join(self.dir, "out")
        with self.assertRaises(SystemExit) as raised:
            fetch_ffmpeg.main(["linux64", "--dest", dest, "--archive", archive])
        self.assertIn("LICENSE.txt", str(raised.exception))
        self.assertEqual(sorted(os.listdir(dest)), [".gdignore", ".gitignore"])

    def test_a_failed_refetch_keeps_the_previous_install(self):
        good = os.path.join(self.dir, "good.tar.xz")
        make_tar(good, {"bin/ffmpeg": b"old", "LICENSE.txt": b"LGPL", "NOTICE.txt": b"n"})
        self.pin("linux64", good, "ffmpeg")
        dest = os.path.join(self.dir, "out")
        fetch_ffmpeg.main(["linux64", "--dest", dest, "--archive", good])
        broken = os.path.join(self.dir, "broken.tar.xz")
        make_tar(broken, {"bin/ffmpeg": b"new"})
        self.pin("linux64", broken, "ffmpeg")
        with self.assertRaises(SystemExit):
            fetch_ffmpeg.main(["linux64", "--dest", dest, "--archive", broken])
        with open(os.path.join(dest, "linux64", "ffmpeg"), "rb") as f:
            self.assertEqual(f.read(), b"old")
        self.assertEqual(sorted(os.listdir(os.path.join(dest, "linux64"))), ["LICENSE.txt", "NOTICE.txt", "ffmpeg"])
        self.assertEqual(sorted(os.listdir(dest)), [".gdignore", ".gitignore", "linux64"])

    def test_a_refetch_replaces_the_previous_install(self):
        dest = os.path.join(self.dir, "out")
        for data in (b"old", b"new"):
            archive = os.path.join(self.dir, data.decode() + ".tar.xz")
            make_tar(archive, {"bin/ffmpeg": data, "LICENSE.txt": b"LGPL", "NOTICE.txt": b"n"})
            self.pin("linux64", archive, "ffmpeg")
            fetch_ffmpeg.main(["linux64", "--dest", dest, "--archive", archive])
        with open(os.path.join(dest, "linux64", "ffmpeg"), "rb") as f:
            self.assertEqual(f.read(), b"new")
        self.assertEqual(sorted(os.listdir(dest)), [".gdignore", ".gitignore", "linux64"])


if __name__ == "__main__":
    unittest.main()
