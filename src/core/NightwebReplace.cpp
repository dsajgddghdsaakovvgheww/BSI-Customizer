#include "NightwebReplace.h"

#include "PatchFile.h"
#include "QtResources.h"

#include <QCryptographicHash>
#include <QDateTime>
#include <QFile>
#include <QFileInfo>
#include <QSet>

namespace NightwebReplace {

namespace {

bool isUiName(const QString &name)
{
    return name.endsWith(QLatin1String(".qml"), Qt::CaseInsensitive)
        || name.endsWith(QLatin1String(".js"), Qt::CaseInsensitive);
}

bool readAll(const QString &path, QByteArray *out, QString *error)
{
    QFile f(path);
    if (!f.open(QIODevice::ReadOnly)) {
        if (error) *error = QStringLiteral("Could not open %1.").arg(path);
        return false;
    }
    *out = f.readAll();
    return true;
}

} // namespace

QList<UiFile> scanUiFiles(const QString &exePath, QString *error)
{
    QByteArray data;
    if (!readAll(exePath, &data, error)) return {};

    const auto scan = QtResources::scanResources(data);
    if (!scan.error.isEmpty()) {
        if (error) *error = scan.error;
        return {};
    }

    QList<UiFile> out;
    QSet<QString> seen;
    for (const auto &file : QtResources::registeredFiles(data)) {
        if (!isUiName(file.name)) continue;
        const QString key = QStringLiteral("%1|%2").arg(file.entryOff).arg(file.name);
        if (seen.contains(key)) continue;
        seen.insert(key);

        UiFile u;
        u.name = file.name;
        u.path = file.path;
        u.entryOff = file.entryOff;
        u.size = QtResources::readFile(data, file).size();
        out << u;
    }
    return out;
}

bool backupExe(const QString &exePath, QString *backupPath, QString *error)
{
    const QFileInfo info(exePath);
    if (!info.isFile()) {
        if (error) *error = QStringLiteral("The EXE to back up does not exist: %1").arg(exePath);
        return false;
    }

    const QString stamp = QDateTime::currentDateTime().toString(QStringLiteral("yyyyMMdd-HHmmss"));
    const QString target = info.absoluteFilePath() + QStringLiteral(".bak-") + stamp;
    if (QFileInfo::exists(target)) {
        if (error) *error = QStringLiteral("Backup already exists, refusing to overwrite: %1").arg(target);
        return false;
    }
    if (!QFile::copy(info.absoluteFilePath(), target)) {
        if (error) *error = QStringLiteral("Could not copy the EXE to %1.").arg(target);
        return false;
    }

    QByteArray original, copy;
    if (!readAll(info.absoluteFilePath(), &original, error) || !readAll(target, &copy, error)) {
        QFile::remove(target);
        return false;
    }
    const bool same = original.size() == copy.size()
        && QCryptographicHash::hash(original, QCryptographicHash::Sha256)
               == QCryptographicHash::hash(copy, QCryptographicHash::Sha256);
    if (!same) {
        QFile::remove(target);
        if (error) *error = QStringLiteral("The backup did not match the original; no patch was written.");
        return false;
    }

    if (backupPath) *backupPath = target;
    return true;
}

bool restoreBackup(const QString &backupPath, const QString &exePath, QString *error)
{
    QByteArray backup, current;
    if (!readAll(backupPath, &backup, error) || !readAll(exePath, &current, error))
        return false;
    return PatchFile::writeVerified(exePath, current, backup, error);
}

} // namespace NightwebReplace
