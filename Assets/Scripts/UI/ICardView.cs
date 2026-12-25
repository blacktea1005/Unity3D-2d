using System;
using System.Collections;

/// <summary>
/// 2D（CardUI）與 3D（Card3D）共用的撲克牌表現層介面，
/// 讓 GameManager 可在不改動核心規則的情況下無痛切換 2D / 3D 牌桌。
/// </summary>
public interface ICardView
{
    event Action<ICardView> OnCardClicked;

    Card CurrentCard { get; }
    bool IsFaceUp { get; }
    bool IsSelected { get; }
    bool IsInked { get; }
    bool IsLocked { get; }
    bool IsSealed { get; }
    CardEnchantment Enchantment { get; }
    bool IsTemporaryCopy { get; }
    bool IsRemoved { get; }

    void Setup(Card card, bool faceUp);
    void SetFaceUp(bool faceUp);
    IEnumerator PlayFlipAnimation(bool faceUp);
    void SetInked(bool inked);
    void SetLocked(bool locked);
    void SetSealed(bool sealedState);
    void SetEnchantment(CardEnchantment enchantment);
    void SetTemporaryCopy(bool isTemp);
    void SetRemoved(bool removed);
    void SetSelected(bool selected);
    void SetInteractable(bool interactable);
}
