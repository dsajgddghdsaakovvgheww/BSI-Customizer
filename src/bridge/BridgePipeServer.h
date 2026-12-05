#pragma once

#include <QJsonObject>
#include <QObject>
#include <QVariantMap>

class QLocalServer;
class QLocalSocket;
class WebBridge;

// Local named-pipe server for the WPF GUI (see docs/WPF-BRIDGE.md).
// One JSON object per line in each direction. Requests go through the same
// WebBridge::invoke() dispatcher the web UI uses, so every gate (sign-in,
// manual test mode, busy guard) still applies. Only one client is accepted;
// a new connection replaces the previous one.
class BridgePipeServer final : public QObject
{
    Q_OBJECT
public:
    explicit BridgePipeServer(WebBridge &bridge, QObject *parent = nullptr);
    bool start();
    QString serverName() const;
    static QString pipeNameForCurrentUser();
    static bool isAllowedMethod(const QString &method);

private:
    void onNewConnection();
    void handleLine(QLocalSocket *socket, const QByteArray &line);
    void sendLine(QLocalSocket *socket, const QJsonObject &object);

    WebBridge &m_bridge;
    QLocalServer *m_server = nullptr;
    QLocalSocket *m_client = nullptr;
    QByteArray m_buffer;
};
