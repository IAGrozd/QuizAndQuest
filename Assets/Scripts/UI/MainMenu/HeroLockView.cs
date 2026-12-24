using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HeroLockView : MonoBehaviour
{
    public Image shade;
    public Button price;
    public TMP_Text amount;
    public Color inaccessible = RewardArt.Tint(0x0c0819,194);
    Color available;
    bool shaking;

    public void Bind(LevelProgressSystem wallet, HeroDefinition hero)
    {
        available = shade.color;
        price.gameObject.SetActive(hero.Class != "Hero");
        amount.text = wallet.Price(hero).ToString();
        price.onClick.AddListener(() =>
        {
            if (!price.interactable || wallet.CanPlay(hero)) return;
            bool bought = wallet.Buy(hero);
            GameSounds.Play(bought ? GameSounds.Bank?.Reward : GameSounds.Bank?.Wrong);
            if (!bought && !shaking) StartCoroutine(Shake());
        });
    }

    public void Refresh(LevelProgressSystem wallet, HeroDefinition hero)
    {
        bool reached = wallet.Reached(hero.Knowledge);
        shade.color = reached ? available : inaccessible;
        price.interactable = reached;
        gameObject.SetActive(!wallet.CanPlay(hero));
    }

    Vector2 origin;
    IEnumerator Shake()
    {
        shaking = true;
        var rect = (RectTransform)price.transform;
        origin = rect.anchoredPosition;
        for (float t = 0; t < .34f; t += Time.unscaledDeltaTime)
        {
            rect.anchoredPosition = origin + Vector2.right * (Mathf.Sin(t * 85) * 8 * (1 - t / .34f));
            yield return null;
        }
        RestorePosition();
    }

    void OnDisable() => RestorePosition();

    void RestorePosition()
    {
        if (shaking && price) ((RectTransform)price.transform).anchoredPosition = origin;
        shaking = false;
    }
}
