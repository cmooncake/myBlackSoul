namespace BlackSoul.Gameplay.Input
{
    /// <summary>
    /// Gameplay 获取玩家输入的唯一入口。
    /// Gameplay 不应该知道输入来自哪种设备。
    /// </summary>
    public interface IPlayerInputSource
    {
        PlayerInputFrame CurrentFrame { get; }
    }
}