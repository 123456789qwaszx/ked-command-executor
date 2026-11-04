using System.Collections;
using UnityEngine;

// BgmPlayer 흉내 — 소리 대신 곡 키와 볼륨. 원본은 두 소스로 크로스페이드하고, 이 흉내는 곡을 바꿀 때 새 곡을 0에서 올린다.
// BGM은 장면 안에서 완결된다(2026-11-03 소유자 결정) — 장면을 열 때 의도만 비우고(Hold) 소리는 그대로 두었다가,
// 장면이 곡을 정한 뒤 맞춘다(Release). 같은 곡이면 끊지 않는다. Hold 동안 들어온 곡 · 정지는 의도와 페이드만 적어 둔다.
public sealed class MiniBgmPlayer
{
    private const float DefaultSettleFade = 1f;

    private readonly MonoBehaviour _host;
    private Coroutine _fadeRoutine;

    private bool _held;
    private float _heldFade = DefaultSettleFade;

    public MiniBgmPlayer(MonoBehaviour host)
    {
        _host = host;
    }

    // 지금 흐르는 곡과 볼륨 — 화면이 그린다.
    public string CurrentKey { get; private set; }
    public float Volume { get; private set; }

    // 지금 흘러야 할 곡. 없으면 null — 감사가 비교하는 값이다.
    public string Intent { get; private set; }

    public bool IsHeld => _held;

    public void Play(string key, float fadeDuration, bool isSkipping)
    {
        if (key == null)
            return;

        Intent = key;

        if (_held)
        {
            _heldFade = isSkipping ? 0f : fadeDuration;
            return;
        }

        if (CurrentKey == key)
            return;

        StopFade();

        if (isSkipping || fadeDuration <= 0f)
        {
            CurrentKey = key;
            Volume = 1f;
            return;
        }

        _fadeRoutine = _host.StartCoroutine(FadeIn(key, fadeDuration));
    }

    public void Stop(float fadeDuration, bool isSkipping)
    {
        Intent = null;

        if (_held)
        {
            _heldFade = isSkipping ? 0f : fadeDuration;
            return;
        }

        StopFade();

        if (isSkipping || fadeDuration <= 0f)
        {
            Silence();
            return;
        }

        _fadeRoutine = _host.StartCoroutine(FadeOut(fadeDuration));
    }

    // 장면 입구 — 의도를 무음으로 비우고, 실제 소리는 Release까지 그대로 둔다.
    public void Hold()
    {
        _held = true;
        _heldFade = DefaultSettleFade;
        Intent = null;

        StopFade();
    }

    // 장면이 곡을 정한 뒤 — 의도와 실제를 맞춘다. 같은 곡이면 그 자리에서 이어 가고(페이드 도중이어도),
    // 다르면 적어 둔 페이드로 바꾸고, 의도가 없으면(장면이 곡을 정하지 않았다) 끊는다.
    public void Release()
    {
        if (!_held)
            return;

        _held = false;
        StopFade();

        if (Intent == null)
        {
            Stop(_heldFade, isSkipping: _heldFade <= 0f);
            return;
        }

        if (CurrentKey == Intent)
        {
            Volume = 1f;
            return;
        }

        Play(Intent, _heldFade, isSkipping: _heldFade <= 0f);
    }

    private IEnumerator FadeIn(string key, float duration)
    {
        CurrentKey = key;
        Volume = 0f;

        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            Volume = Mathf.Clamp01(elapsed / duration);
            yield return null;
        }

        Volume = 1f;
        _fadeRoutine = null;
    }

    private IEnumerator FadeOut(float duration)
    {
        float startVolume = Volume;

        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            Volume = Mathf.Lerp(startVolume, 0f, elapsed / duration);
            yield return null;
        }

        Silence();
        _fadeRoutine = null;
    }

    private void Silence()
    {
        CurrentKey = null;
        Volume = 0f;
    }

    private void StopFade()
    {
        if (_fadeRoutine == null)
            return;

        _host.StopCoroutine(_fadeRoutine);
        _fadeRoutine = null;
    }
}
