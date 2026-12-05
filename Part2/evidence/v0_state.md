# Стан v0 (описова фіксація)

v0 = прототип на початку Частини 2, до змін, перелічених у
`docs/ChangeLog_v0_to_v1.md`. Окремий запуск v0 не зберігався; нижче —
фактичні фрагменти коду до змін, зафіксовані під час роботи.

## NightCycle.cs — був різкий світанок

```csharp
// Ніч триває до останніх 12% часу: небо не світліє зарано.
float dawn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.88f, 1f, session.Progress));

RenderSettings.fogStartDistance = Mathf.Lerp(28f, 34f, dawn);
RenderSettings.fogEndDistance = Mathf.Lerp(EnemySpawner.FogEnd, 52f, dawn);
```

Наслідок: майже весь забіг темно, різкий перехід на фіналі.

## WeaponViewModel.cs — оберталась вся модель

```csharp
float spinTwist = spinWeapon ? _reloadProgress * 300f : 0f;
...
_kick * 6f + _swayX * 60f + Mathf.Sin(_walkPhase) * _walk * 1.6f + spinTwist + ...
```

`Hands` були дітьми `_modelRoot`, тому разом із мечем обертались кисті.

## Escape — без перевірки модифікаторів

```csharp
if (Input.GetKeyDown(KeyCode.Escape))
    SetCursorLocked(!_cursorLocked);
```

Аналогічно в `PauseMenu.cs`. `Input.backButtonLeavesApp` не встановлювався.

## Перекат — окремої анімації не було

`CharacterAnimationController.AliasNames` містив лише
`Spawn, Idle, Walk, Run, Attack, Hit, Death, Reload, Shoot, Magic`.
Аватар використовував FabSkeleton, у якого немає Dodge-кліпів.

## Дзеркало — без ліхтаря, з персонажем

```csharp
_camera.cullingMask = ~0;
```

Власного Light не було; `PlayerLamp` обертався разом із main camera.

## Храм — резервний спавн був надто далеким

```csharp
float radius = temple ? Random.Range(30f, 46f) : Random.Range(minRadius, maxRadius);
```

---

Цей файл є описовим доказом v0. Для повноти бажано зберегти окремий запуск v0
наступного разу, коли прототип заморожуватиметься перед ітерацією.
