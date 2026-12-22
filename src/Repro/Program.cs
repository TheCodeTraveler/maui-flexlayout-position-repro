using System.Reflection;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Layouts;
using Repro;

// Usage: dotnet run -c Release --project src/Repro -- bug|control
var part = args.Length > 0 ? args[0] : string.Empty;

// Every page is a 300x200 row: a 50x40 view, a nested 100x60 FlexLayout and another 50x40 view.
var inTheRow = new Frames(Nested: new Rect(50, 0, 100, 60), Last: new Rect(150, 0, 50, 40));
var outOfTheRow = new Frames(Nested: new Rect(0, 0, 100, 60), Last: new Rect(50, 0, 50, 40));

Scenario[]? scenarios = part switch
{
	"bug" =>
	[
		new("Object initializer", CreatePageWithPositionInInitializer, FlexPosition.Absolute, inTheRow),
		new("XAML", () => new NestedFlexLayoutPage(), FlexPosition.Absolute, inTheRow),
		new("Set after the parent, then removed and added again", CreatePageWithNestedLayoutAddedAgain, FlexPosition.Absolute, inTheRow)
	],
	"control" =>
	[
		new("Set after the parent", CreatePageWithPositionSetAfterParent, FlexPosition.Absolute, outOfTheRow),
		new("Not set", () => CreatePage(CreateNestedLayout()), FlexPosition.Relative, inTheRow)
	],
	_ => null
};

if (scenarios is null)
{
	Console.Error.WriteLine("Usage: Repro bug|control");
	return 2;
}

var mauiVersion = typeof(FlexLayout).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "unknown";
Console.WriteLine($"Microsoft.Maui.Controls {mauiVersion}");

var isPartAsDescribed = true;
List<string> summaryRows = [];
foreach (var scenario in scenarios)
{
	var outer = (FlexLayout)scenario.CreatePage().Content;
	var nested = (FlexLayout)outer[1];
	((IFlexLayout)outer).Layout(300, 200);
	var observed = new Frames(outer.GetFlexFrame(nested), outer.GetFlexFrame(outer[2]));

	isPartAsDescribed &= nested.Position == scenario.Position && observed == scenario.Observed;

	var correct = scenario.Position is FlexPosition.Absolute ? outOfTheRow : inTheRow;
	Console.WriteLine($"{scenario.Name}: Position={nested.Position}, nested {Format(observed.Nested)}, last {Format(observed.Last)}; {scenario.Position} should give nested {Format(correct.Nested)}, last {Format(correct.Last)}");
	summaryRows.Add($"| {scenario.Name} | {nested.Position} | `{Format(correct.Nested)}` | `{Format(observed.Nested)}` | `{Format(correct.Last)}` | `{Format(observed.Last)}` |");
}

Console.WriteLine($"FLEXLAYOUT POSITION REPRO RESULT part={part} ok={isPartAsDescribed} scenarios={scenarios.Length}");
WriteSummary();
return isPartAsDescribed ? 0 : 1;

static ContentPage CreatePage(FlexLayout nested) => new()
{
	Content = new FlexLayout
	{
		new BoxView { WidthRequest = 50, HeightRequest = 40 },
		nested,
		new BoxView { WidthRequest = 50, HeightRequest = 40 }
	}
};

static FlexLayout CreateNestedLayout() => new() { WidthRequest = 100, HeightRequest = 60 };

static ContentPage CreatePageWithPositionInInitializer()
	=> CreatePage(new FlexLayout { Position = FlexPosition.Absolute, WidthRequest = 100, HeightRequest = 60 });

static ContentPage CreatePageWithPositionSetAfterParent()
{
	var nested = CreateNestedLayout();
	var page = CreatePage(nested);
	nested.Position = FlexPosition.Absolute;
	return page;
}

static ContentPage CreatePageWithNestedLayoutAddedAgain()
{
	var page = CreatePageWithPositionSetAfterParent();
	var outer = (FlexLayout)page.Content;
	var nested = outer[1];
	outer.Remove(nested);
	outer.Insert(1, nested);
	return page;
}

static string Format(Rect frame) => FormattableString.Invariant($"({frame.X}, {frame.Y}, {frame.Width} x {frame.Height})");

void WriteSummary()
{
	var verdict = (part, isPartAsDescribed) switch
	{
		("bug", true) => $"PASS: bug reproduced on Microsoft.Maui.Controls {mauiVersion}: Position is Absolute, but the layout stays in the row.",
		("bug", false) => $"FAIL: bug NOT reproduced on Microsoft.Maui.Controls {mauiVersion}: Position may now be applied.",
		(_, true) => $"PASS: clean on Microsoft.Maui.Controls {mauiVersion}: the frames match Position.",
		_ => $"FAIL: the control part is not clean on Microsoft.Maui.Controls {mauiVersion}."
	};

	Directory.CreateDirectory("results");
	File.WriteAllLines(Path.Combine("results", $"{part}.md"),
	[
		$"### {part} part",
		string.Empty,
		$"**{verdict}**",
		string.Empty,
		"| How Position is set | Position | Nested frame for that Position | Nested frame observed | Last view for that Position | Last view observed |",
		"|---|---|---|---|---|---|",
		.. summaryRows
	]);
}

record Frames(Rect Nested, Rect Last);

record Scenario(string Name, Func<ContentPage> CreatePage, FlexPosition Position, Frames Observed);
