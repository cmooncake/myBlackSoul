using UnityEngine;

namespace BlackSoul.Gameplay.Input
{
    /// <summary>
    /// 表示 Gameplay 在当前帧需要使用的玩家输入。
    /// 不包含键盘、鼠标或手柄等具体设备信息。
    /// </summary>
    public readonly struct PlayerInputFrame
    {
        public Vector2 Move { get; }
        public Vector2 Look { get; }

        public PlayerInputFrame(Vector2 move, Vector2 look)
        {
            Move = move;
            Look = look;
        }

        public static PlayerInputFrame Empty =>
            new PlayerInputFrame(Vector2.zero, Vector2.zero);
    }
}