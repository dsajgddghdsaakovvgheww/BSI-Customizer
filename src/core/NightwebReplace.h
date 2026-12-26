#pragma once

#include <QByteArray>
#include <QList>
#include <QString>

// Nightweb UI replacement, step 1: find every UI file inside the player EXE
// and make a verified backup before anything is written.
namespace NightwebReplace {

struct UiFile
{
    QString name;     // leaf name stored in the Qt resource tree, e.g. "PlrSidebar.qml"
    QString path;     // resource path when the tree provides it; may be empty
    qint64 entryOff = -1;
    qint64 size = 0;  // size of the decoded source
};

// List every .qml and .js resource in the EXE. Read-only.
QList<UiFile> scanUiFiles(const QString &exePath, QString *error);

// Copy the EXE to "<name>.bak-<yyyyMMdd-HHmmss>" beside it and confirm the
// copy is byte-identical (size and SHA-256). On failure the copy is removed.
bool backupExe(const QString &exePath, QString *backupPath, QString *error);

// Put a verified backup back over the EXE.
bool restoreBackup(const QString &backupPath, const QString &exePath, QString *error);

} // namespace NightwebReplace
