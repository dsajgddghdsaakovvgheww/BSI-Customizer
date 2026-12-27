// Nightweb replacement for UiSlider. Original code; keeps the public property
// names callers use (pSize, pColor, pRecommendedValueText, pSelectedValueText,
// pRangeValueVisibility). The Nightweb tokens drive the look.
import QtQuick 2.15
import QtQuick.Controls 2.15
import QtQuick.Layouts 1.15
import "NightwebTheme.js" as T

Slider {
    id: iControl

    property QtObject pSize
    property QtObject pColor
    property string pRecommendedValueText: ""
    property string pSelectedValueText: ""
    property bool pRangeValueVisibility: false

    padding: 0
    implicitWidth: 200
    implicitHeight: 40

    handle: Rectangle {
        x: iControl.leftPadding + iControl.visualPosition * (iControl.availableWidth - width)
        y: header.visible ? header.implicitHeight + 4 : 4
        width: 16
        height: 16
        radius: 8
        color: iControl.enabled ? T.colors.text : T.colors.textDim
        border.width: 2
        border.color: iControl.pressed ? T.colors.ember : T.colors.ionBlue
    }

    background: Rectangle {
        color: "transparent"
    }

    contentItem: ColumnLayout {
        spacing: 4

        RowLayout {
            id: header
            Layout.fillWidth: true
            visible: iControl.pSelectedValueText !== "" || iControl.pRecommendedValueText !== ""
            Text {
                visible: text !== ""
                text: iControl.pSelectedValueText
                font.family: T.fonts.body
                font.pixelSize: 12
                color: T.colors.ember
            }
            Text {
                visible: text !== ""
                Layout.alignment: Qt.AlignRight
                text: iControl.pRecommendedValueText
                font.family: T.fonts.body
                font.pixelSize: 11
                color: T.colors.textDim
            }
        }

        Rectangle {
            Layout.fillWidth: true
            implicitHeight: 4
            radius: 2
            color: iControl.enabled ? T.colors.line : T.colors.panel
            Rectangle {
                width: iControl.visualPosition * parent.width
                height: parent.height
                radius: 2
                gradient: Gradient {
                    orientation: Gradient.Horizontal
                    GradientStop { position: 0.0; color: T.colors.ember }
                    GradientStop { position: 1.0; color: T.colors.ionBlue }
                }
            }
        }

        RowLayout {
            Layout.fillWidth: true
            visible: iControl.pRangeValueVisibility
            Text {
                text: iControl.from
                font.family: T.fonts.body
                font.pixelSize: 11
                color: T.colors.textDim
            }
            Text {
                Layout.alignment: Qt.AlignRight
                text: iControl.to
                font.family: T.fonts.body
                font.pixelSize: 11
                color: T.colors.textDim
            }
        }
    }
}
