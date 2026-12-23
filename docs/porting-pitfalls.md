# Porting pitfalls

Kotlin, Java and Android code whose closest C# equivalent behaves differently. Each entry gives upstream's behaviour and how to reproduce it in C#.

## Kotlin expressions and order of evaluation

| Upstream | Upstream behaviour | C# difference | Reproduce with |
|---|---|---|---|
| `a ?: if (c) { x } else { y } ?: b` | An `if` whose branches are braced blocks ends at the closing brace, so the last `?:` applies to the whole `if`: when `c` holds and `x` is null, `b` is still used. | `a ?? (c ? x : b)` uses `b` only when `c` is false. | `a ?? (c ? x : y) ?? b`. |
| An enum's `name` | The constant as declared in Kotlin, in upper case with underscores: `WeatherCode.PARTLY_CLOUDY.name` is "PARTLY_CLOUDY". | A C# enum's `ToString()` gives its C# name, such as "PartlyCloudy". | The upstream name rebuilt from the value's upstream identifier, such as `Id.ToUpperInvariant()` for weather codes in `DebugService`. |
| `val x = expression` in a class body | Computed once, when the object is built. | A property with a getter body (`=>`) is computed on every read, so a value that depends on the current time can change between reads. | A field or an `init` property set when the object is built. |
| A check that reads state built up earlier in the same function, such as a list of errors | The check sees everything recorded before it in upstream's order. | Moving the check earlier, or copying the state into a local before it is complete, misses what is recorded after. | The same order of statements as upstream. |

Where Kotlin reads two ways, compiling a small Kotlin test settles it.

## Weather source JSON

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| NWS `Duration.parseIsoString(...).inWholeHours.toInt()` and `Calendar.add(HOUR_OF_DAY, ...)` | Days are 24 hours; signed duration components are allowed. Whole hours truncate, then narrow to 32 bits before the 360-hour limit. Hours advance by elapsed time through daylight-saving transitions. | `TimeSpan` has a smaller range and no matching restricted ISO parser; converting local wall times can skip or duplicate instants. | `NwsDuration` retains the narrowing and nanosecond/millisecond ranges; NWS expands UTC instants with `AddHours`. Its source test pins fractional hours, a narrowing overflow and the repeated autumn hour. |
| `DateSerializer`, `ISO8601Utils.parse` | Accept compact dates and hour-only offsets, clamp seconds 60–62 to 59 and truncate fractional seconds to milliseconds. A timestamp needs a time zone; a date alone uses the device's zone. | System.Text.Json's `DateTimeOffset` reader rejects leap seconds and compact forms and can retain sub-millisecond precision. | `SourceDateConverter`; `MfServiceTests` pins the time-zone and fractional-second cases. Dates before the Gregorian cutover retain a calendar difference. |
| `List<Date>.getOrNull` | Returns null outside the list. | `ElementAtOrDefault` on a `DateTimeOffset` array returns the default date outside the array. | Check the array length before selecting a date; `MetNoServiceTests` pins the empty alert interval. |
| `Objects.hash`, Java string and date hashes | Use a 31-based array hash, UTF-16 string hashes and the XOR of a timestamp's low and high 32 bits. | .NET string hashes are randomized, and `HashCode` does not use Java's algorithm. | `MfService.ObjectsHash` keeps alert identifiers stable with the source's component types; `MfServiceTests` pins an alert identifier. |
| `StringOrStringListSerializer` | A string becomes a one-item list. Array primitives become their textual contents, including `null`; nested arrays and objects become empty strings. | System.Text.Json's string-array reader rejects numeric and Boolean elements. | `MfStringListConverter`; the overseas bulletin test pins the mixed array. |
| `SimpleDateFormat.parse` | Lenient calendar fields roll into the surrounding date, and RFC 822 offsets and general time-zone names are accepted. | .NET's exact date parser rejects out-of-range calendar fields and uses different time-zone patterns. | `Icu.ParseDate` uses [ICU date parsing](https://unicode-org.github.io/icu-docs/apidoc/dev/icu4c/udat_8h.html) with lenient parsing enabled; `ClimWebServiceTests` pins an overflowed day and an offset. |
| Kotlin `String.trim` | Whitespace includes separator categories, tabs/newlines and controls U+001C–U+001F, but excludes U+0085. | .NET's `String.Trim` includes U+0085 and excludes U+001C–U+001F. | `ClimWebService.Trim` retains the Kotlin set; its alert-text test pins both control characters. |

## Rounding

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| `roundToInt()`, `roundToLong()`, Java `Math.round` | Halves round towards positive infinity: 2.5 gives 3, −2.5 gives −2. Kotlin's rounding calls reject `NaN` and saturate out-of-range values. | `Math.Round` rounds halves to even by default; `AwayFromZero` turns −2.5 into −3. An unchecked cast does not guarantee saturation. Even `Floor(value + 0.5)` changes `0.49999999999999994` to 1 and changes the exact integer 4503599627370497. | `UnitRounding.RoundToLong` rejects NaN, compares the fractional part against 0.5 before addition and saturates explicitly. `UnitFormatting.RoundToInt` and `AirQualityIndex` then clamp to the int bounds. `QuantityConversionTests` and the formatting tests pin these differences. |
| `kotlin.math.round()`, Java `Math.rint` | Halves round to even: 2.5 gives 2, 3.5 gives 4. | None, but the name looks like `roundToInt()` and behaves differently from it. | `Math.Round(value)`. |
| ICU `NumberFormatter`, `NumberFormat`, `DecimalFormat` | Halves round to even unless a rounding mode is set. | `Math.Round(value, decimals, MidpointRounding.AwayFromZero)` rounds them away from zero. | `Math.Round(value, decimals)`, or the rounding mode the upstream formatter sets. |

## Number formatting

Upstream formats numbers with `Number.format` in `weather-unit/.../formatting/NumberFormatting.kt`, on top of ICU.

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| `Precision.maxFraction(n)`, `maximumFractionDigits = n` | At most `n` decimals, with no trailing zeros: 4.0 gives "4", 4.25 at one decimal gives "4.2". | `"F"` and `"N"` pad every decimal: 4.0 gives "4.0". | A custom format with optional digits, such as `"0.#"` for one decimal. |
| `Precision.integer()` after `roundToInt()` | A whole number rounded half towards positive infinity. | See Rounding. | Round with `Math.Floor(value + 0.5)` first, then format. |
| ICU grouping | Thousands are grouped following the locale's minimum grouping digits: "1,013" in English. | `"F"` and `"0.#"` never group, and `"N"` always groups. | A format with a group separator, such as `"#,##0.#"`, checked against the locale's minimum grouping digits. |
| `SignDisplay.ALWAYS` | A plus sign before positive values. | Standard formats show no plus sign. | A section format such as `"+0;-0;0"`. |
| `NumberFormat.getPercentInstance` with `maximumFractionDigits` | Formats a fraction with half-even rounding, optional decimals and locale percent spacing, including a non-breaking space in French. | .NET's standard `P` format pads all requested decimals, and `PercentPositivePattern` describes placement without retaining the original spacing character. | `PercentFormatting`: round the percent value to even, use optional fraction digits, and retain French CLDR's non-breaking space. |

## CLDR text

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| `MeasureFormat`, `NumberFormatter` with a unit, `RelativeDateTimeFormatter`, `ListFormatter` | Unit names, durations, relative times and lists in CLDR's words, such as "1 hour, 30 minutes" or "5 min. ago". | .NET formats numbers and dates, but has no unit names, relative times or list patterns. | `Icu` in `src/Localization/`, which calls Windows' `icu.dll`, with upstream's string fallback when a function is missing. |

## Integer arithmetic

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| `a.mod(b)`, `Math.floorMod` | The result has the sign of `b`: −1 mod 24 gives 23. | `%` gives the sign of `a`: −1 % 24 gives −1. | `((a % b) + b) % b`. |
| `Math.floorDiv` | Rounds the quotient down: −7 / 2 gives −4. | `/` truncates towards zero: −7 / 2 gives −3. | `Math.Floor((double)a / b)`, or a check on the remainder. |

Kotlin's `/` and `%` behave like C#'s.

## Floating point

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| `Float` values and literals such as `60f` | 32-bit precision. | `double` keeps more digits, so a comparison or a stored value can differ. | `float` wherever the result is compared, stored or displayed at full precision. |
| `Float.toInt()` | Truncates finite values towards zero, converts `NaN` to zero and saturates infinities and out-of-range values to integer bounds. | An unchecked C# floating-point cast does not guarantee these results. | Explicit `NaN` and bound checks before casting, as in `TrendCoordinates`. Equal plot and reference-line bounds, or a zero paired-histogram maximum, can produce non-finite coordinates. |
| `Double.toLong()` after converting a whole-number quantity | Truncates towards zero, maps NaN to zero and saturates at the long bounds. Conversion of a large input long to double can itself put the value outside the long range. | An unchecked double-to-long cast does not provide the same contract. | `UnitRounding.ToLong`, used after conversion by the quantity constructors and the Beaufort conversion. |
| `==` on `Double?` or other values not typed as `Double` | Uses `equals`: `NaN == NaN` is true and `0.0 == -0.0` is false. | `==` on `double?` follows IEEE 754: `NaN == NaN` is false. | `.Equals` where upstream compares nullable or boxed values. |

## Collections

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| `sorted`, `sortedBy`, `sortedWith`, `sortBy` | Stable: equal elements keep their order. | `List.Sort` and `Array.Sort` are unstable. | LINQ `OrderBy` and `ThenBy`, which are stable. |
| `average()` on an empty collection | Returns `NaN`. | LINQ `Average` throws on an empty sequence of non-nullable numbers. | A check for an empty sequence. |
| `maxOrNull()`, `minOrNull()` | Return `null` on an empty collection. | LINQ `Max` and `Min` throw on an empty sequence of non-nullable values. | `MaxBy`, a nullable sequence, or a check for an empty sequence. |
| `mutableMapOf`, `associate`, `associateBy` and other default maps | `LinkedHashMap`: iteration follows insertion order by contract, so `entries.firstOrNull { … }` finds the earliest inserted match. | `Dictionary` enumerates in insertion order only while nothing has been removed, and does not promise it. | `Dictionary` filled in upstream's order and never removed from, as `WeatherRefresher`'s current air quality relies on; `OrderedDictionary<TKey, TValue>` where entries are removed. |
| `a until b`, `a..<b` and `a..b` | `until` and `..<` exclude `b`, while `..` includes it. | A `for` loop states its bound explicitly. | `i < b` for `until`, `i <= b` for `..`. |

## Text and culture

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| `lowercase()`, `uppercase()` | Culture-independent. | `ToLower()` and `ToUpper()` use the current culture. | `ToLowerInvariant()` and `ToUpperInvariant()`. |
| `compareTo` and `sorted()` on strings | Ordinal comparison of UTF-16 code units. | `string.Compare`, `CompareTo` and `OrderBy` on strings compare by culture. | `StringComparer.Ordinal` and `string.CompareOrdinal`. |
| `Double.toString()`, `Int.toString()` | Culture-independent. | `ToString()` uses the current culture. | `ToString(CultureInfo.InvariantCulture)` for storage and identifiers, `Strings.Culture` for display. |
| `Double.toString()` or `"$double"` in text other apps read | Always has a fraction ("48.0") and switches to an exponent below 0.001 and from 10,000,000 ("1.0E-4"). | `ToString(CultureInfo.InvariantCulture)` writes "48" and "0.0001". | `JavaNumberText.Format`; `JavaNumberTextTests` pins both forms. |
| `String.format` | Uses the default locale. | `string.Format` uses the current culture. | An explicit culture. |

## Dates and time zones

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| `Calendar` and `Date` with a location's `TimeZone` | Days, hours and day boundaries fall in the location's time zone. | `DateTime.Now`, `ToLocalTime` and `DateTimeKind.Local` use the computer's time zone. | `TimeZoneInfo.ConvertTime` with the location's IANA time zone. |
| A location's time zone in Android's conversions and its ICU formatting | Upstream converts and formats with the device's time zone data. | Windows has two: `TimeZoneInfo` reads Windows' registry rules, and `icu.dll` carries its own database, which can be older; a Windows 11 machine with ICU 72.1 carries tzdata 2022g, which still puts Morocco at UTC+1 after its return to UTC+0 in September 2026. | `Icu.FormatDate` passes ICU a fixed-offset zone such as `GMT+00:00` from `TimeZoneInfo.GetUtcOffset`, unless the "Windows time zones" switch is off. |
| `Duration.toComponents` | Whole hours truncate towards zero and the remaining minutes and seconds keep the duration's sign. | Flooring `TimeSpan.TotalHours` turns −90 minutes into −2 hours and −30 minutes. | Divide ticks by ticks per hour using integer division, then use the minute and second components, as checked by `DurationFormattingTests`. |
| `Calendar.set(HOUR_OF_DAY, …)` on a lenient calendar | A local hour skipped by a daylight saving change is read with the offset before the change, so it moves forward by the skipped time. | `TimeZoneInfo` reports the hour as invalid, and a `DateTimeOffset` built from it needs an offset chosen by the caller. | Take the offset of the previous day for an invalid local time, as `DetailsChartAxes.GetHourOfDay` does. |
| `Date.toTimezone(timeZone)`, then differences between shifted dates | Shifts a date so that the computer's time zone shows the location's clock time, to the second; a difference between two shifted dates is a wall-clock difference, except across a daylight saving change of the computer's own time zone. | A `DateTimeOffset` keeps its instant, so the difference between two dates counts real elapsed time. | The location's clock times as `DateTime` values without a kind, truncated to the second, as `RiseProgress` does. The computer's own daylight saving changes are not reproduced. |
| `\d` in a Java regular expression | Matches the ASCII digits 0 to 9 only. | `\d` in .NET matches every Unicode decimal digit, such as Arabic-Indic digits. | `[0-9]`, as `NumberAnimTextBlock` uses. |
| `System.currentTimeMillis()` intervals | Differences of millisecond timestamps, accurate on average at any frame rate. | `Environment.TickCount64` advances every 15.6 ms on Windows, and truncating each `Stopwatch` interval to whole milliseconds loses the fraction every frame. | Whole-millisecond timestamps from `Stopwatch.GetTimestamp()`, subtracted, as `WeatherAnimationView` does. |
| `String.matches(Regex)` | True only when the whole string matches. | `Regex.IsMatch` finds a match anywhere, and `$` also matches before a final line break. | Check that the match starts at 0 and covers the whole text, as `EditTextDialogViewModel` does. |
| `DateFormatSymbols.getMonths()` | Month names in their formatting form, which differs from the standalone form in languages such as Polish. | `DateTimeFormatInfo.MonthNames` is the standalone form. | `DateTimeFormatInfo.MonthGenitiveNames`. |
| `Math.signum(double)` | Returns NaN for NaN and the signed zero for zero. | `Math.Sign` returns an integer and throws on NaN. | `d > 0 ? 1.0 : d < 0 ? -1.0 : d`. |
| `Collator.getInstance(locale).compare` | Sorts by the language's collation rules. | Ordinal comparison sorts by code point. | `StringComparer.Create(culture, ignoreCase: false)`. |

## Native solar dates

`DateOnly.AddDays` throws before year 1 and after year 9999, while the native solar calendar also represents earlier years. The adjacent UTC dates are therefore checked as day numbers before constructing them. A native event outside `DateTimeOffset`'s range returns no calculation instead of escaping as an exception. `SolarCalculatorTests` pins the .NET minimum date and dates above the native year limit.

## Platform

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| Android's network check before a refresh | Without a connection, the refresh stops with a network error and the saved weather is left untouched. | `NetworkInterface.GetIsNetworkAvailable()` is true whenever any adapter is up, including VPN and Hyper-V virtual adapters, so most offline cases pass. | Windows' connectivity level for the internet connection profile. |
| A finger dragging a scrolling list | The content moves exactly as far as the finger. | WPF's `ScrollViewer.OnMouseWheel` moves a fixed wheel step for every wheel event, whatever its delta, so a precision touchpad's many small events scroll far ahead of the fingers; WPF raises no event at all for horizontal wheel input. | A `ScrollViewer` class handler scrolling `delta / 120` of a step (`ProportionalWheelScroll`), and a window message hook for `WM_MOUSEHWHEEL` (`HorizontalWheel`). |
| `isMotionReduced`, an animator duration scale of zero | Android itself stops every animation, and the settings show the animation switches off and unavailable. | Windows' "Animation effects" setting (`SystemParameters.ClientAreaAnimation`) is the closest equivalent, but WPF animations keep running when it is off. | `ClientAreaAnimation` for the settings' availability, and `AnimationEffects.Apply` on every animation: with the setting off, its begin time becomes zero and its speed a billion times faster, so it ends on its first frame, as an animator with a zero duration scale ends at once, start delay included. Code that waits for an animator's start delay by itself, as `AbstractMainViewHolder` does through `startDelay`, keeps waiting, since Android's getter returns the unscaled delay. |
| An activity's `onStop` | Called whenever the activity leaves the screen, including when another activity opens on top of it or the app goes to the background. | A WPF page view model has no lifetime events. | `MainViewModel.OnCurrentPageChanged` when the screen changes, and `App.OnExit` for the screen open when the app exits. |

Android manages application process and activity lifetime. A WPF executable starts a separate process on each launch, so `SingleInstance` gates startup before persistence is initialized and forwards activation through a named pipe. A named mutex acquired by a thread must be released by that same thread; an asynchronous continuation need not resume there. The instance gate therefore retains an unowned mutex handle and uses the constructor's `createdNew` result. `SingleInstanceTests` checks exclusion, handle cleanup and repeated activation after asynchronous calls.

Windows named pipes need `PipeOptions.Asynchronous` for cancellation of a pending `WaitForConnectionAsync`. `CurrentUserOnly` checks both the account and elevation level on Windows. Foreground focus is also restricted: the newly launched process grants permission with `AllowSetForegroundWindow` before sending the activation request. The listener posts to the UI dispatcher without waiting for it, so cancellation and disposal cannot deadlock with the UI thread.

## SQLite transactions

With foreign keys enabled, renaming a parent identifier does not rename the dependent rows. Updating the parent alone fails when its children still reference the old identifier. `LocationRepository.UpdateAsync` enables SQLite's transaction-scoped `defer_foreign_keys`, renames the parent and all dependent location identifiers, then commits with the constraints still enforced. A collision or failed child update rolls back the whole rename. Deferred checks automatically reset after commit or rollback, as described in [SQLite's pragma documentation](https://www.sqlite.org/pragma.html#pragma_defer_foreign_keys). The database regression cases cover renames and rollback with foreign keys enabled.

## Views

| Upstream | Upstream behaviour | WPF difference | Reproduce with |
|---|---|---|---|
| Vico `LineCartesianLayer.rememberLine` without an interpolator | Straight lines between points: the default is `Interpolator.Sharp`. | A smooth curve looks natural but is not the default. | Straight `LineTo` segments; curves only where upstream passes `Interpolator.cubic`, with Vico's control-point formula. |
| Vico color scales (`LineFill.colorScale`, `AreaFill.colorScale`) | A Skia gradient from the top of the chart to its bottom; stops outside the visible range are pinned to the edges, each at least at the previous position. | A WPF gradient laid out over the values' own range blends colors beyond the edges. | Gradient stops at `1 − (value − min) / range`, clamped between the previous stop and 1. |
| A view's translation, such as `translationX` while a card slides | Each view has its own position that code can change. | A transform declared in a `DataTemplate` is frozen and shared, so changing it throws `InvalidOperationException`. | A new transform created in code for the element that moves. |
| Theme resources while constructing a view | Android's themed context supplies the resources during inflation. | A WPF user control loads its XAML in its constructor, before it is attached to its parent. Static resource references cannot depend on that parent's resource dictionary at this point. | Install the active theme in application resources before constructing the views, or provide the required resources locally. |
| A vertical layout with `wrap_content` height | Its height is the content's height. | A WPF child in a star-sized grid row can occupy the entire remaining window. Bottom alignment then leaves an empty area above the content. | A stack panel measured by a scroll viewer, without a viewport-sized minimum height. |
| `dpToPx(4.5f).toInt()` for a histogram half-width | Truncates after conversion to physical pixels. | A fixed 4.5-DIP WPF half-width keeps a fractional pixel instead. | Multiply by the display scale using float arithmetic, truncate, then divide by that scale before drawing in WPF. |
| `getDimensionPixelSize(…).times(scale).roundToInt()` for the size of items side by side | Every item is a whole number of pixels wide, so neighbours touch. | A WPF width may be a fraction of a pixel, such as 67 at 150 % (100.5 pixels). `UseLayoutRounding` then rounds each item's position and width separately, which leaves a one-pixel gap between some of them. | `TextScale.ScaleToWholePixels`. |
| `android:textStyle="bold"` with `android:textFontWeight` | From Android 9, the weight wins: `bold` with `textFontWeight="300"` draws light text. | Copying `textStyle="bold"` as `FontWeight="Bold"` draws bold text. | The `textFontWeight` value: 300 is `Light`, 700 is `Bold`. |
| Text views aligned by their top, with `includeFontPadding="false"` | The text box starts at the font's ascent, so a large and a small text aligned at the top sit where Roboto's ascent puts them. | A WPF `TextBlock` uses the selected font's ascent, and Segoe UI has more room above its digits than Roboto, growing with the font size: a small unit beside a large number rises. | The bundled Roboto for text whose vertical position depends on its ascent, with margins that remove the difference in vertical metrics: Android's Roboto has an ascent of 1900 and a descent of 500 per 2048 units, the bundled Roboto 2146 and 555. The header temperature's margins take 246/2048 of the font size off the top and 55/2048 off the bottom. |

## Right-to-left layouts

| Upstream | Upstream behaviour | WPF difference | Reproduce with |
|---|---|---|---|
| A right-to-left layout | Layouts mirror; a canvas, an image and a drawable not marked `autoMirrored` are drawn as they are, and a view that wants mirroring flips its own drawing, as `ArcProgress`, `SunMoonView` and `PolylineAndHistogramView` do. | Everything under a right-to-left element is mirrored, `OnRender` drawings and images included, so a rotated wind arrow points to the opposite side. | `FlowDirection="LeftToRight"` on images, icons and the canvases upstream does not mirror, and `LayoutDirection.IsRightToLeft` where upstream flips positions itself. |
| `Canvas.drawText` and Vico's text on a mirrored chart | The text keeps its letters the right way round. | A `FormattedText` or glyph run whose direction differs from the surface's is shown mirrored: WPF lays right-to-left text out mirrored, to be drawn on a mirrored surface. | Text laid out in the surface's own direction, or mirrored back about its own box, as in `AstroCardView`. |
| A text view's text direction | First strong character, falling back to the layout's direction, so "15°C" stays left to right in Arabic. | A `TextBlock` or `FormattedText` takes its base direction from its flow direction alone, so mixed text such as "15°C" is ordered right to left in a right-to-left layout. | `BidiText`, which puts such text between two marks (LRM or RLM) of its first strong letter's direction; WPF's text engine ignores Unicode's embedding characters (LRE, RLE, PDF). |
| A horizontal list in a right-to-left layout | Starts at the right; a finger drags the content with it. | A mirrored `ScrollViewer` counts its offset from the right, so a sideways wheel delta, given in screen directions, scrolls the wrong way. | The delta negated for a right-to-left viewer, in `HorizontalWheel`. |

| Digits in a language with its own, such as Arabic or Bengali | ICU and Java's formatting write the language's CLDR default digits. | .NET writes Latin digits, and WPF substitutes digits by Windows' regional format unless told otherwise. | `NativeDigits`, an explicit number substitution on every window, menu, tooltip and drawn text. |
| A font without a script's letters | Android falls back to a system font for any missing glyph. | A bundled font given alone relies on WPF's implicit fallback. | The bundled Roboto names `Global User Interface` after it. |
| A language code MSBuild does not know, such as `cpe` | Built into the app like any other folder. | `.resx` files with an unknown culture go into the main assembly, where no language looks them up. | `Culture`, `WithCulture` and `LogicalName` on those files, with `RespectAlreadyAssignedItemCulture`. |

## Card text and drawing

A WPF `FormattedText` uses the selected Windows font and has no letter-spacing property. Sun/moon labels instead use the bundled Roboto faces and `TextFormatter`, keeping shaped glyph clusters together when applying the Material label spacing. Width limits include the added spacing, and ellipsizing removes whole text elements. Glyph runs returned by `TextLine.GetIndexedGlyphRuns` use baseline-relative origins; when the card supplies a line's top edge, add `TextLine.Baseline` to the drawing translation. Omitting it raises the text while leaving its title and phase icons in place.

Perform the astro control's integer division and truncation after multiplying by display density. Dividing an odd physical width by two before the radius calculation differs from halving its DIP width. The sun/moon drawables also subtract two physical pixels from their radius, while the phase control truncates its four-DIP padding to an integer pixel count.

| Upstream | Upstream behaviour | WPF difference | Reproduce with |
|---|---|---|---|
| `android:fontVariationSettings` on a variable font, such as the clock's `'wght' 700, 'XOPQ' 175, 'XTRA' 603` | Android draws the font at those axis values. | WPF's `Typeface` has no font variation settings, and `FontWeight` cannot set the other axes. | `VariableFontInstance`, which opens the instance through DirectWrite and draws its glyph outlines. |
| A text's line height with `includeFontPadding="false"` | `StaticLayout` takes, of Paint's integer ascent, rounded by Skia's `floor(x + 0.5)`, and Minikin's line ascent rounded by `Math.round`, the one further from the baseline, and the same for the descent. | A WPF text line's height comes from WPF's own font metrics. | The font's hhea ascender and descender scaled and rounded both ways, as `ClockCardView`'s font does. |

## Colors

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| `Color.colorToHSV`, `Color.HSVToColor` | Computed in single precision. Saturation and value are pinned to 0–1 before conversion, a saturation within 1/4096 of zero gives a grey, a hue outside 0–360 counts as 0, and each component rounds half up. Transparent black brightened at night becomes opaque grey `#404040`. | .NET and WPF have no HSV conversion; a double-precision or `Math.Round` version can land one byte away, and `Math.Clamp` keeps `NaN`. | `HsvColor` in `src/Colors/`; `HsvColorTests` pins the clamped and rounded cases. The rules come from Skia's `SkRGBToHSV` and `SkHSVToColor`, which are not in `upstream/`, and still need checking against an Android device. |

## Android resources

| Upstream | Upstream behaviour | .NET difference | Reproduce with |
|---|---|---|---|
| `getQuantityString` | Picks the plural form with ICU's CLDR rules for the language. | `.resx` has no plurals, and a rule copied from an older CLDR version can differ, such as Romanian 101 or Hebrew 20. | `PluralRules`: Windows' ICU first, then a table pinned to ICU by `PluralRulesTests`. |
| Locale matching of resource folders | Android chooses the closest `values-*` folder by its own locale matching. | `ResourceManager` only falls back through parent cultures, so zh-SG never reaches zh-CN and sl never reaches sl-SI. | `AppLanguages.Resolve`, which turns such a Windows language into the shipped variant sharing its closest ancestor, and compares likely scripts so sr-Latn does not take Cyrillic sr. |
| `Locale.forLanguageTag` for any code | Accepts any well-formed tag, such as `cpe`. | `CultureInfo.GetCultureInfo` throws `CultureNotFoundException` for a code Windows does not know, which without ICU includes some upstream languages. | `AppLanguages.GetCulture`, which gives null instead. |
| `Locale.getDisplayName(locale)` | Joins ICU's language and country names with " (" and ")" in every language. | `CultureInfo.NativeName` and ICU's `uloc_getDisplayName` follow each language's own pattern, such as full-width brackets in Chinese. | `Icu.GetOwnDisplayName`. |
| String resources | A string missing from a language falls back to the default language. | `ResourceManager` falls back through parent cultures. | `Strings`, which falls back to English. |
| `@string/` references, in strings and arrays | Resolved in the current language when the app runs, so an untranslated alias such as `openmeteo_weather_text_clear_sky` shows the French text of the string it points to. | A `.resx` file holds plain text, so a reference resolved once in English stays English in every language. | The string importer, which writes each language's resolution of every reference into that language's file. |
| Default animation interpolator | `ValueAnimator` and `ViewPropertyAnimator` without an interpolator use `AccelerateDecelerateInterpolator`, `cos((t + 1)π) / 2 + 0.5`. | A WPF `DoubleAnimation` without an easing function is linear. | `SineEase` with `EaseInOut`, the same curve, in `ManagementView`. |
| Java `Math.signum(double)` | Returns a double: 1.0, -1.0, the value itself for ±0.0 and NaN. | `Math.Sign` returns an int and throws on NaN. | `ColorMath.JavaSignum`. |
| Java `Math.toDegrees`, `Math.toRadians` | Multiply by the constants 57.29577951308232 and 0.017453292519943295. | `double.RadiansToDegrees` and `DegreesToRadians` divide by π, which can differ in the last bit. | `ColorMath.JavaToDegrees` and `JavaToRadians`. |
| Java `Math.log1p`, `Math.expm1` | Precise for small arguments. | .NET has no precise equivalent: `Math.Log(1 + x)` and `Math.Exp(x) - 1` lose precision near 0. | `ColorMath.Log1p` and `Expm1`, accurate to a few units in the last place; the last bits of Java's fdlibm results are not reproduced. |
| Java `Math.pow`, `Math.cbrt`, `Math.hypot` | Java allows `Math.pow` and `Math.cbrt` an error of one unit in the last place. | `Math.Pow`, `Math.Cbrt` and `double.Hypot` come from the C runtime and can differ from Java in the last bit. | Not reproduced; `src/MaterialColors/` rounds colors to 8-bit channels, which absorbs a last-bit difference except at an exact rounding boundary. |
