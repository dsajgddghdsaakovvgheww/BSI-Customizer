// Nightweb replacement for UiButton. Original code; keeps the public property
// names callers use (pSize, pColor, asset, extn, pImageAfterText, pSubText,
// btnGradient). pSize and pColor are accepted but the Nightweb tokens drive the look.
import QtQuick 2.15
import QtQuick.Controls 2.15
import QtQuick.Layouts 1.15
import "NightwebTheme.js" as T

Button {
    id: iControl

    property QtObject pSize
    property QtObject pColor
    property string asset
    property string extn: ".svg"
    property bool pImageAfterText: false
    property bool pExtraWidthAvailable: false
    property string pSubText: ""
    property Gradient btnGradient: null

    readonly property color fillColor: down ? Qt.darker(T.colors.panelHi, 1.15)
                                            : hovered ? T.colors.panelHi : T.colors.panel
    readonly property color strokeColor: down ? T.colors.ember
                                              : hovered ? T.colors.ionBlue : T.colors.line
    readonly property color labelColor: enabled ? T.colors.text : T.colors.textDim

    // Same shape as the original pColorState so callers that read it still work.
    readonly property QtObject pColorState: QtObject {
        readonly property color background: iControl.fillColor
        readonly property color borderColor: iControl.strokeColor
        readonly property color textColor: iControl.labelColor
        readonly property color subTextColor: T.colors.textDim
        readonly property var borderGradient: null
    }

    implicitWidth: Math.max(120, contentRow.implicitWidth + 2 * T.spacing.m)
    implicitHeight: 40
    padding: 0
    spacing: T.spacing.s
    font.family: T.fonts.body
    font.pixelSize: 13
    text: "Label"

    background: Rectangle {
        radius: T.radius.small
        color: iControl.fillColor
        border.width: 1
        border.color: iControl.strokeColor
        gradient: iControl.btnGradient
        Behavior on color { ColorAnimation { duration: 120 } }
        Behavior on border.color { ColorAnimation { duration: 120 } }
    }

    contentItem: ColumnLayout {
        spacing: 2
        RowLayout {
            id: contentRow
            Layout.alignment: Qt.AlignHCenter
            spacing: iControl.spacing
            Image {
                visible: iControl.asset !== "" && !iControl.pImageAfterText
                source: iControl.asset !== "" ? iControl.asset + iControl.extn : ""
                sourceSize: Qt.size(16, 16)
                Layout.preferredWidth: 16
                Layout.preferredHeight: 16
            }
            Text {
                text: iControl.text
                font: iControl.font
                color: iControl.labelColor
                elide: Text.ElideRight
                horizontalAlignment: Text.AlignHCenter
            }
            Image {
                visible: iControl.asset !== "" && iControl.pImageAfterText
                source: iControl.asset !== "" ? iControl.asset + iControl.extn : ""
                sourceSize: Qt.size(16, 16)
                Layout.preferredWidth: 16
                Layout.preferredHeight: 16
            }
        }
        Text {
            visible: iControl.pSubText !== ""
            Layout.alignment: Qt.AlignHCenter
            text: iControl.pSubText
            font.family: T.fonts.body
            font.pixelSize: 11
            color: T.colors.textDim
        }
    }
}
