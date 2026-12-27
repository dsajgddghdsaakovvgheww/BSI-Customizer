// Nightweb replacement for UiComboBox. Original code; keeps the public property
// names callers use. pColor/pSize are accepted; Nightweb tokens drive the look.
import QtQuick 2.15
import QtQuick.Controls 2.15
import "NightwebTheme.js" as T

ComboBox {
    id: iControl

    property QtObject pColor
    property QtObject pColorState
    property QtObject pSize
    property bool pErrorState: false
    property real pContentRightPadding: 0
    property real pMaxDropDownHeight: 240
    property string pVisibilityRole: ""

    implicitWidth: 200
    implicitHeight: 36
    font.family: T.fonts.body
    font.pixelSize: 13
    leftPadding: 12
    rightPadding: 12 + pContentRightPadding

    background: Rectangle {
        radius: T.radius.small
        color: iControl.pressed ? T.colors.panelHi : T.colors.panel
        border.width: 1
        border.color: iControl.pErrorState ? T.colors.ember
                    : iControl.activeFocus ? T.colors.ionBlue : T.colors.line
    }

    contentItem: Text {
        leftPadding: 0
        text: iControl.displayText
        font: iControl.font
        color: iControl.enabled ? T.colors.text : T.colors.textDim
        verticalAlignment: Text.AlignVCenter
        elide: Text.ElideRight
    }

    indicator: Text {
        x: iControl.width - width - 12
        y: (iControl.height - height) / 2
        text: "v"
        font.family: T.fonts.body
        font.pixelSize: 11
        color: T.colors.textDim
    }

    popup: Popup {
        y: iControl.height + 4
        width: iControl.width
        implicitHeight: Math.min(contentItem.implicitHeight + 8, iControl.pMaxDropDownHeight)
        padding: 4
        background: Rectangle {
            radius: T.radius.small
            color: T.colors.panelHi
            border.width: 1
            border.color: T.colors.line
        }
        contentItem: ListView {
            clip: true
            implicitHeight: contentHeight
            model: iControl.popup.visible ? iControl.delegateModel : null
            currentIndex: iControl.highlightedIndex
        }
    }

    delegate: ItemDelegate {
        width: iControl.width - 8
        height: 32
        highlighted: iControl.highlightedIndex === index
        contentItem: Text {
            text: iControl.textAt(index)
            font: iControl.font
            color: T.colors.text
            verticalAlignment: Text.AlignVCenter
            elide: Text.ElideRight
        }
        background: Rectangle {
            radius: 6
            color: highlighted ? T.colors.line : "transparent"
        }
    }
}
