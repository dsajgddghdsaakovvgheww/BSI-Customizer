#include "BridgePipeServer.h"

#include "chromium/WebBridge.h"

#include <QByteArray>
#include <QJsonDocument>
#include <QJsonObject>
#include <QLocalServer>
#include <QLocalSocket>
#include <QSet>
#include <QString>

namespace {

// Must match docs/WPF-BRIDGE.md and WebBridge::invoke. Unknown names are
// refused here before they reach the dispatcher.
const QSet<QString> &allowedMethods()
{
    static const QSet<QString> methods = {
        "aboutPageReport",
        "applyAboutPage",
        "applyGradient",
        "applyLayoutTweak",
        "applyPreset",
        "applyRemovals",
        "applySettingsPanelRebuild",
        "applyTheme",
        "bootLogoPreview",
        "bootPatch",
        "checkUpdates",
        "clearSettingsPanelAsset",
        "detectInstalls",
        "detectInstances",
        "extractAllResources",
        "extractResource",
        "fpsAnalyze",
        "fpsDetect",
        "fpsPatch",
        "fpsRestore",
        "gifRpcApply",
        "gifRpcInspect",
        "gifRpcRestore",
        "integrityCheck",
        "integrityPatch",
        "integrityRestore",
        "listResources",
        "loadGradients",
        "loadTheme",
        "maintenance",
        "measureResource",
        "openExeFolder",
        "openNativeTool",
        "previewHex",
        "purgePlayerCache",
        "readInterface",
        "readResource",
        "readTheme",
        "readWorkspace",
        "recolorTogglesFromPreset",
        "replaceResource",
        "resetThemeEdits",
        "restoreBackup",
        "rpcidFind",
        "rpcidNames",
        "rpcidReplace",
        "rpcidSetName",
        "rpcidStatus",
        "rpcidUndo",
        "saveResource",
        "saveSettingsPanelProfile",
        "scanResources",
        "setAboutProfile",
        "setAppearance",
        "setFpsAutoDetect",
        "setPaths",
        "setSettingsPanelAsset",
        "setThemeEdit",
        "signOut",
        "updates",
        "useInstall",
        "videoControl",
        "workspace"
    };
    return methods;
}

QJsonObject errorReply(qint64 id, const QString &message)
{
    return QJsonObject{{QStringLiteral("id"), id},
                       {QStringLiteral("ok"), false},
                       {QStringLiteral("error"), message}};
}

} // namespace

BridgePipeServer::BridgePipeServer(WebBridge &bridge, QObject *parent)
    : QObject(parent), m_bridge(bridge)
{
    m_server = new QLocalServer(this);
    m_server->setSocketOptions(QLocalServer::UserAccessOption);
    connect(m_server, &QLocalServer::newConnection, this, &BridgePipeServer::onNewConnection);
    connect(&m_bridge, &WebBridge::stateChanged, this, [this](const QVariantMap &state) {
        if (!m_client) return;
        sendLine(m_client, QJsonObject{{QStringLiteral("event"), QStringLiteral("stateChanged")},
                                       {QStringLiteral("state"), QJsonObject::fromVariantMap(state)}});
    });
}

bool BridgePipeServer::start()
{
    const QString name = pipeNameForCurrentUser();
    QLocalServer::removeServer(name); // clear a stale pipe left by a crashed run
    return m_server->listen(name);
}

QString BridgePipeServer::serverName() const
{
    return m_server->fullServerName();
}

QString BridgePipeServer::pipeNameForCurrentUser()
{
    QString user = qEnvironmentVariable("USERNAME");
    if (user.isEmpty()) user = qEnvironmentVariable("USER");
    if (user.isEmpty()) user = QStringLiteral("default");
    QString safe;
    for (const QChar ch : user)
        if (ch.isLetterOrNumber() || ch == QLatin1Char('-') || ch == QLatin1Char('_')) safe += ch;
    return QStringLiteral("bsi-customizer-") + safe;
}

bool BridgePipeServer::isAllowedMethod(const QString &method)
{
    return allowedMethods().contains(method);
}

void BridgePipeServer::onNewConnection()
{
    while (m_server->hasPendingConnections()) {
        QLocalSocket *next = m_server->nextPendingConnection();
        if (m_client) {
            m_client->disconnectFromServer();
            m_client->deleteLater();
        }
        m_client = next;
        m_buffer.clear();
        connect(next, &QLocalSocket::readyRead, this, [this, next] {
            m_buffer += next->readAll();
            int newline = m_buffer.indexOf('\n');
            while (newline >= 0) {
                const QByteArray line = m_buffer.left(newline);
                m_buffer.remove(0, newline + 1);
                handleLine(next, line);
                newline = m_buffer.indexOf('\n');
            }
        });
        connect(next, &QLocalSocket::disconnected, this, [this, next] {
            if (m_client == next) {
                m_client = nullptr;
                m_buffer.clear();
            }
            next->deleteLater();
        });
    }
}

void BridgePipeServer::handleLine(QLocalSocket *socket, const QByteArray &line)
{
    const QJsonDocument doc = QJsonDocument::fromJson(line);
    if (!doc.isObject()) {
        sendLine(socket, errorReply(0, QStringLiteral("Malformed request.")));
        return;
    }
    const QJsonObject request = doc.object();
    const qint64 id = request.value(QStringLiteral("id")).toInteger();
    const QString method = request.value(QStringLiteral("method")).toString();
    if (!isAllowedMethod(method)) {
        sendLine(socket, errorReply(id, QStringLiteral("Unknown method.")));
        return;
    }
    const QVariantMap args = request.value(QStringLiteral("args")).toObject().toVariantMap();
    // Synchronous, on the GUI thread, exactly like the web UI path.
    const QVariantMap value = m_bridge.invoke(method, args);
    const bool ok = value.value(QStringLiteral("ok"), true).toBool();
    QJsonObject reply{{QStringLiteral("id"), id},
                      {QStringLiteral("ok"), ok},
                      {QStringLiteral("value"), QJsonObject::fromVariantMap(value)}};
    if (!ok)
        reply.insert(QStringLiteral("error"),
                     value.value(QStringLiteral("msg"), QStringLiteral("The request failed.")).toString());
    sendLine(socket, reply);
}

void BridgePipeServer::sendLine(QLocalSocket *socket, const QJsonObject &object)
{
    QByteArray bytes = QJsonDocument(object).toJson(QJsonDocument::Compact);
    bytes.append('\n');
    socket->write(bytes);
}
