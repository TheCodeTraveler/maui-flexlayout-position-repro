# maui-flexlayout-position-repro

`FlexLayout.Position` is lost when it is set before the `FlexLayout` has a parent. XAML and object initializers set it that early, so `<FlexLayout Position="Absolute">` inside another `FlexLayout` is laid out as `Relative`. Set after the parent, the same value works.

CI: [proving run](https://github.com/TheCodeTraveler/maui-flexlayout-position-repro/actions/runs/51161138461)

Upstream issue: https://github.com/dotnet/maui/issues/42256

## Reproduce locally

No device or workload. It needs the .NET 11.0.100 SDK.

```
dotnet run -c Release --project src/Repro -- bug      # exit 0: Position is Absolute, but the layout is placed as Relative
dotnet run -c Release --project src/Repro -- control  # exit 0: set after the parent, or not set, the frames match Position
```

## Observed vs expected

A 300 x 200 `FlexLayout` row holds a 50 x 40 view, a nested 100 x 60 `FlexLayout` and another 50 x 40 view. The numbers are what `GetFlexFrame` returns: x, y, width x height:

| How `Position="Absolute"` is set | Nested layout | Last view | |
|---|---|---|---|
| Object initializer | `50, 0, 100 x 60` | `150, 0, 50 x 40` | wrong, same as `Relative` |
| XAML | `50, 0, 100 x 60` | `150, 0, 50 x 40` | wrong, same as `Relative` |
| After the parent, then removed and added again | `50, 0, 100 x 60` | `150, 0, 50 x 40` | wrong, same as `Relative` |
| After the parent | `0, 0, 100 x 60` | `50, 0, 50 x 40` | right: out of the row, at 0, 0 |

`Position` itself reads `Absolute` in all four rows.

## Versions

- CI: `Microsoft.Maui.Controls` 11.0.20, SDK 11.0.100 (`global.json`), a `net11.0` console app, runners `ubuntu-24.04` and `windows-2025`.
- Run locally on macOS with the same result: 11.0.20, 10.0.130, 11.0.30-ci.inflight.26620.18 and 12.0.0-ci.main.26622.2.

## The two parts

[`.github/workflows/repro.yml`](.github/workflows/repro.yml) is green only when the bug part shows the bug and the control part is clean. Each part prints `FLEXLAYOUT POSITION REPRO RESULT part=<part> ok=<bool>` and writes a table to the job summary.

| Part | Proves |
|---|---|
| `bug` | `Position="Absolute"` from an object initializer, from XAML, and after a remove and add, is not applied |
| `control` | `Absolute` set after the parent is applied, and a layout without `Position` stays in the row |

## Root cause and fix

`FlexLayout` creates its flex item when it gets a parent. `InitLayoutProperties` then copies `AlignContent`, `AlignItems`, `Direction`, `JustifyContent` and `Wrap` to that item, but not `Position`.

[`fix/flexlayout-position.patch`](fix/flexlayout-position.patch) copies `Position` too, and adds tests. It applies to dotnet/maui `main` at `d2f9a3c8921399f12c5d10353d69d093ee35a629`. There, the whole `Controls.Core.UnitTests` suite has 2 failures with only the new tests, and none with the fix too (9,961 passed, 26 skipped). CI here doesn't build MAUI, so that run was local.
