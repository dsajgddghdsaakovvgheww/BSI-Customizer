// Nightweb boot screen. Drawn entirely in code: no images or fonts bundled.
import QtQuick
import QtQuick.Controls
import "NightwebTheme.js" as T

Rectangle {
    id: boot
    width: 640
    height: 380
    color: T.colors.bg
    radius: 0

    // Emitted when the progress bar reaches 100 %. Hook this to the player's own load step.
    signal finished()
    property real progress: 0.0
    property int durationMs: 2600

    // Web-line background: radial threads that fade in as the boot runs.
    Canvas {
        id: web
        anchors.fill: parent
        opacity: 0.25 + 0.75 * boot.progress
        onPaint: {
            var ctx = getContext("2d");
            ctx.reset();
            var cx = width / 2, cy = height * 0.42;
            var rings = 6, spokes = 14;
            ctx.strokeStyle = T.withAlpha(T.colors.ionBlue, 0.22);
            ctx.lineWidth = 1;
            for (var s = 0; s < spokes; ++s) {
                var a = (Math.PI * 2 * s) / spokes;
                ctx.beginPath();
                ctx.moveTo(cx, cy);
                ctx.lineTo(cx + Math.cos(a) * width, cy + Math.sin(a) * width);
                ctx.stroke();
            }
            for (var r = 1; r <= rings; ++r) {
                ctx.beginPath();
                var rad = r * 46;
                for (var s2 = 0; s2 <= spokes; ++s2) {
                    var b = (Math.PI * 2 * s2) / spokes;
                    var px = cx + Math.cos(b) * rad, py = cy + Math.sin(b) * rad;
                    if (s2 === 0) ctx.moveTo(px, py); else ctx.lineTo(px, py);
                }
                ctx.strokeStyle = T.withAlpha(T.colors.ember, 0.10 + 0.04 * r);
                ctx.stroke();
            }
        }
        Connections {
            target: boot
            function onProgressChanged() { web.requestPaint(); }
        }
    }

    Column {
        anchors.centerIn: parent
        anchors.verticalCenterOffset: -30
        spacing: T.spacing.s

        Text {
            anchors.horizontalCenter: parent.horizontalCenter
            text: "NIGHTWEB"
            color: T.colors.text
            font.family: T.fonts.display
            font.pixelSize: 56
            font.letterSpacing: 6
        }
        Text {
            anchors.horizontalCenter: parent.horizontalCenter
            text: "CUSTOMIZER  ·  4.1.5"
            color: T.colors.ember
            font.family: T.fonts.body
            font.pixelSize: 13
            font.letterSpacing: 3
        }
    }

    Column {
        anchors.horizontalCenter: parent.horizontalCenter
        anchors.bottom: parent.bottom
        anchors.bottomMargin: 36
        width: 360
        spacing: T.spacing.s

        Rectangle {
            width: parent.width
            height: 4
            radius: 2
            color: T.colors.line
            Rectangle {
                width: parent.width * boot.progress
                height: parent.height
                radius: 2
                gradient: Gradient {
                    orientation: Gradient.Horizontal
                    GradientStop { position: 0.0; color: T.colors.ember }
                    GradientStop { position: 1.0; color: T.colors.ionBlue }
                }
            }
        }
        Text {
            width: parent.width
            horizontalAlignment: Text.AlignHCenter
            text: boot.progress < 1.0 ? "Initializing " + Math.round(boot.progress * 100) + "%" : "Ready"
            color: T.colors.textDim
            font.family: T.fonts.body
            font.pixelSize: 12
        }
    }

    NumberAnimation {
        id: run
        target: boot
        property: "progress"
        from: 0.0
        to: 1.0
        duration: boot.durationMs
        easing.type: Easing.OutCubic
        onStopped: if (boot.progress >= 1.0) boot.finished()
    }

    Component.onCompleted: run.start()
}
