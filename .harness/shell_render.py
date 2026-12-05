"""Render the production app shell (src/qml/Main.qml) offscreen to PNG.

Backend objects are stubs: enough for the shell to lay out and draw. Page
content that needs real engines may show empty/placeholder areas; this checks
the window chrome, navigation and palette, not engine behaviour.

    /path/to/venv/bin/python .harness/shell_render.py [page_index] [out.png]
"""
import os
import pathlib
import shutil
import sys
import tempfile

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
os.environ.setdefault("QSG_RHI_BACKEND", "software")

from PySide6.QtCore import QObject, Property, Signal, Slot, QUrl, QTimer, QCoreApplication
from PySide6.QtGui import QColor, QGuiApplication
from PySide6.QtQml import QQmlApplicationEngine
from PySide6.QtQuick import QQuickWindow

REPO = pathlib.Path(__file__).resolve().parents[1]
SRC = REPO / "src" / "qml"


def build_module_dir():
    """Mirror src/qml as module BSICustomizer, with a qmldir listing its types."""
    root = pathlib.Path(tempfile.mkdtemp(prefix="bsi-qml-"))
    dest = root / "BSICustomizer"
    shutil.copytree(SRC, dest)
    lines = ["module BSICustomizer", "singleton Theme 1.0 Theme.qml"]
    for qml in sorted(dest.rglob("*.qml")):
        rel = qml.relative_to(dest).as_posix()
        name = qml.stem
        if name in ("Theme", "Main") or rel.startswith("pages/"):
            continue
        lines.append(f"{name} 1.0 {rel}")
    (dest / "qmldir").write_text("\n".join(lines) + "\n", encoding="utf-8")
    return dest


class Named(QObject):
    """Stub with the properties the shell reads; anything else is undefined."""

    def __init__(self, **values):
        super().__init__()
        self._values = values

    def _get(self, key):
        return self._values.get(key)


class Backend(QObject):
    busyChanged = Signal()
    logLine = Signal(str, str)
    def __init__(self):
        super().__init__()
        self._busy = False
        self._installs = [{"profile": "BlueStacks 5", "exe": "C:/BS5/HD-Player.exe"}]
        self._exe = "C:/BS5/HD-Player.exe"
    def g_busy(self): return self._busy
    busy = Property(bool, g_busy, notify=busyChanged)
    def g_installs(self): return self._installs
    installs = Property("QVariantList", g_installs, constant=True)
    def g_exe(self): return self._exe
    exePath = Property(str, g_exe, constant=True)
    @Slot(int)
    def useInstall(self, index): pass
    @Slot(result="QVariantMap")
    def purgePlayerCache(self): return {"msg": ""}
    @Slot(result="QVariantMap")
    def settingsPanelRebuildState(self): return {}


class Auth(QObject):
    authorizedChanged = Signal()
    def __init__(self):
        super().__init__()
    def g_auth(self): return True
    authorized = Property(bool, g_auth, notify=authorizedChanged)
    @Slot()
    def signOut(self): pass


class Themes(QObject):
    def __init__(self):
        super().__init__()
    def g_eff(self): return 0
    effectiveTheme = Property(int, g_eff, constant=True)
    def g_accent(self): return QColor("#7C5CFF")
    accentColor = Property(QColor, g_accent, constant=True)
    reduceMotion = Property(bool, lambda self: False, constant=True)
    backgroundMotion = Property(bool, lambda self: False, constant=True)


def main():
    page = int(sys.argv[1]) if len(sys.argv) > 1 else 12
    out = pathlib.Path(sys.argv[2] if len(sys.argv) > 2 else REPO / ".harness/out/shell.png")
    out.parent.mkdir(parents=True, exist_ok=True)

    app = QGuiApplication(sys.argv[:1])
    qml_dir = build_module_dir()
    engine = QQmlApplicationEngine()
    engine.addImportPath(str(qml_dir.parent))
    keep = {
        "backend": Backend(),
        "auth": Auth(),
        "themes": Themes(),
        "settings": Named(),
        "sysinfo": Named(),
        "updates": Named(),
        "webBridge": Named(),
    }
    for name, obj in keep.items():
        engine.rootContext().setContextProperty(name, obj)

    engine.load(QUrl.fromLocalFile(str(qml_dir / "Main.qml")))
    if not engine.rootObjects():
        print("FAILED: Main.qml did not load")
        return 1
    win = engine.rootObjects()[0]
    if not isinstance(win, QQuickWindow):
        print("FAILED: root is not a QQuickWindow")
        return 1
    print("root loaded", flush=True)
    win.setProperty("width", 1420)
    win.setProperty("height", 920)

    def finish():
        if page != 12:
            pages = win.findChild(QObject, "studioPageStack")
            if pages is not None:
                pages.setProperty("currentIndex", page)
        import time
        for _ in range(60):
            QCoreApplication.processEvents()
            time.sleep(0.05)
        try:
            image = win.grabWindow()
            image.save(str(out))
            print(f"saved {out} {image.width()}x{image.height()}", flush=True)
        except Exception as exc:  # keep the event loop from hanging
            print(f"FAILED to grab: {exc}", flush=True)
        app.quit()

    QTimer.singleShot(1500, finish)
    app.exec()
    return 0


if __name__ == "__main__":
    sys.exit(main())
