using DgmlViewer.Models;
using Microsoft.Msagl.Drawing;

namespace DgmlViewer.Services;

public static class LayoutService
{
    public static LayerDirection ToLayerDirection(LayoutDirectionOption direction) =>
        direction switch
        {
            LayoutDirectionOption.TopToBottom => LayerDirection.TB,
            LayoutDirectionOption.BottomToTop => LayerDirection.BT,
            LayoutDirectionOption.LeftToRight => LayerDirection.LR,
            LayoutDirectionOption.RightToLeft => LayerDirection.RL,
            _ => LayerDirection.TB
        };

    public static LayoutDirectionOption FromLayerDirection(LayerDirection d) =>
        d switch
        {
            LayerDirection.TB => LayoutDirectionOption.TopToBottom,
            LayerDirection.BT => LayoutDirectionOption.BottomToTop,
            LayerDirection.LR => LayoutDirectionOption.LeftToRight,
            LayerDirection.RL => LayoutDirectionOption.RightToLeft,
            _ => LayoutDirectionOption.TopToBottom
        };
}