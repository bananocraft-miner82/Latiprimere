using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Input;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer;

/// <summary>
/// The menu opened on the chosen element, by right-clicking it on the canvas or in the outline, or with Shift+F10 or
/// the Menu key (ADR 0081, D7 as amended, and D12): the same in both, each item one of the designer's commands, so
/// it's enabled as the toolbar's are.
/// </summary>
internal static class ElementMenu
{
	/// <summary>The kinds of element offered to insert, in the toolbox's groups: <see langword="null"/> between them.</summary>
	private static readonly (NewElementKind Kind, string Name)?[] Offered =
	[
		(NewElementKind.Text, DesignerStrings.ElementText),
		(NewElementKind.Image, DesignerStrings.ElementImage),
		(NewElementKind.Barcode, DesignerStrings.ElementBarcode),
		(NewElementKind.Table, DesignerStrings.ElementTable),
		(NewElementKind.PageNumber, DesignerStrings.ElementPageNumber),
		null,
		(NewElementKind.Line, DesignerStrings.ElementLine),
		(NewElementKind.Box, DesignerStrings.ElementBox),
		(NewElementKind.Ellipse, DesignerStrings.ElementEllipse),
		(NewElementKind.Spacer, DesignerStrings.ElementSpacer),
		(NewElementKind.PageBreak, DesignerStrings.ElementPageBreak),
		null,
		(NewElementKind.Panel, DesignerStrings.ElementPanel)
	];

	/// <summary>The ready-made blocks offered to insert, in a menu of their own.</summary>
	private static readonly (NewElementKind Kind, string Name)[] OfferedBlocks =
	[
		(NewElementKind.Heading, DesignerStrings.BlockHeading),
		(NewElementKind.LabelValue, DesignerStrings.BlockLabelValue),
		(NewElementKind.Address, DesignerStrings.BlockAddress),
		(NewElementKind.Total, DesignerStrings.BlockTotal),
		(NewElementKind.Letterhead, DesignerStrings.BlockLetterhead),
		(NewElementKind.TwoColumns, DesignerStrings.BlockTwoColumns),
		(NewElementKind.Signature, DesignerStrings.BlockSignature)
	];

	/// <summary>
	/// Makes the menu.
	/// </summary>
	/// <param name="designer">The designer whose commands it gives.</param>
	/// <returns>The menu.</returns>
	public static ContextMenu Make(DocumentDesignerViewModel designer)
	{
		ArgumentNullException.ThrowIfNull(designer);

		MenuItem table = ElementMenu.Item(DesignerStrings.ToolTable);
		KeyModifiers both = KeyModifiers.Alt | KeyModifiers.Shift;
		table.Items.Add(ElementMenu.Item(DesignerStrings.TableInsertColumnLeft, designer.InsertColumnLeftCommand, gesture: new KeyGesture(Key.Left, both)));
		table.Items.Add(ElementMenu.Item(DesignerStrings.TableInsertColumnRight, designer.InsertColumnRightCommand, gesture: new KeyGesture(Key.Right, both)));
		table.Items.Add(ElementMenu.Item(DesignerStrings.TableInsertRowAbove, designer.InsertRowAboveCommand, gesture: new KeyGesture(Key.Up, both)));
		table.Items.Add(ElementMenu.Item(DesignerStrings.TableInsertRowBelow, designer.InsertRowBelowCommand, gesture: new KeyGesture(Key.Down, both)));
		table.Items.Add(new Separator());
		table.Items.Add(ElementMenu.Item(DesignerStrings.TableDeleteColumn, designer.DeleteColumnCommand, gesture: new KeyGesture(Key.Back, both)));
		table.Items.Add(ElementMenu.Item(DesignerStrings.TableDeleteRow, designer.DeleteRowCommand, gesture: new KeyGesture(Key.Delete, both)));
		table.Items.Add(new Separator());
		table.Items.Add(ElementMenu.Item(DesignerStrings.TableChooseColumn, designer.ChooseColumnCommand));
		table.Items.Add(ElementMenu.Item(DesignerStrings.TableChooseRow, designer.ChooseRowCommand));
		table.Items.Add(ElementMenu.Item(DesignerStrings.TableChooseTable, designer.ChooseTableCommand));

		// Placed items to each other, or an element's alignment in its space: across, down, and then spacing and sizes
		MenuItem align = ElementMenu.Item(DesignerStrings.MenuAlignment);
		align.Items.Add(ElementMenu.Item(EnumChoices.Name(ElementAlignment.Left), designer.ArrangeCommand, Arrangement.Left));
		align.Items.Add(ElementMenu.Item(EnumChoices.Name(ElementAlignment.Centre), designer.ArrangeCommand, Arrangement.Centre));
		align.Items.Add(ElementMenu.Item(EnumChoices.Name(ElementAlignment.Right), designer.ArrangeCommand, Arrangement.Right));
		align.Items.Add(ElementMenu.Item(EnumChoices.Name(ElementAlignment.Fill), designer.ArrangeCommand, Arrangement.Fill));
		align.Items.Add(new Separator());
		align.Items.Add(ElementMenu.Item(EnumChoices.Name(VerticalAlignment.Top), designer.ArrangeCommand, Arrangement.Top));
		align.Items.Add(ElementMenu.Item(EnumChoices.Name(VerticalAlignment.Middle), designer.ArrangeCommand, Arrangement.Middle));
		align.Items.Add(ElementMenu.Item(EnumChoices.Name(VerticalAlignment.Bottom), designer.ArrangeCommand, Arrangement.Bottom));
		align.Items.Add(new Separator());
		align.Items.Add(ElementMenu.Item(DesignerStrings.ArrangeSpaceAcross, designer.ArrangeCommand, Arrangement.SpaceAcross));
		align.Items.Add(ElementMenu.Item(DesignerStrings.ArrangeSpaceDown, designer.ArrangeCommand, Arrangement.SpaceDown));
		align.Items.Add(ElementMenu.Item(DesignerStrings.ArrangeSameWidth, designer.ArrangeCommand, Arrangement.SameWidth));
		align.Items.Add(ElementMenu.Item(DesignerStrings.ArrangeSameHeight, designer.ArrangeCommand, Arrangement.SameHeight));

		// Which of a panel's placed items are drawn over the others
		KeyModifiers shifted = KeyModifiers.Control | KeyModifiers.Shift;
		MenuItem order = ElementMenu.Item(DesignerStrings.MenuDrawingOrder);
		order.Items.Add(ElementMenu.Item(DesignerStrings.MenuBringToFront, designer.BringToFrontCommand, gesture: new KeyGesture(Key.OemCloseBrackets, shifted)));
		order.Items.Add(ElementMenu.Item(DesignerStrings.MenuBringForward, designer.BringForwardCommand, gesture: new KeyGesture(Key.OemCloseBrackets, KeyModifiers.Control)));
		order.Items.Add(ElementMenu.Item(DesignerStrings.MenuSendBackward, designer.SendBackwardCommand, gesture: new KeyGesture(Key.OemOpenBrackets, KeyModifiers.Control)));
		order.Items.Add(ElementMenu.Item(DesignerStrings.MenuSendToBack, designer.SendToBackCommand, gesture: new KeyGesture(Key.OemOpenBrackets, shifted)));

		ContextMenu menu = new ContextMenu();
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuOpen, designer.OpenChosenCommand, gesture: new KeyGesture(Key.F2)));
		menu.Items.Add(new Separator());
		menu.Items.Add(ElementMenu.Kinds(designer, DesignerStrings.MenuInsertBefore, designer.InsertBeforeCommand));
		menu.Items.Add(ElementMenu.Kinds(designer, DesignerStrings.MenuInsertAfter, designer.InsertAfterCommand));
		menu.Items.Add(ElementMenu.Kinds(designer, DesignerStrings.MenuInsertInto, designer.InsertIntoCommand));
		menu.Items.Add(new Separator());
		menu.Items.Add(align);
		menu.Items.Add(order);
		menu.Items.Add(new Separator());
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuCut, designer.CutCommand, gesture: new KeyGesture(Key.X, KeyModifiers.Control)));
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuCopy, designer.CopyCommand, gesture: new KeyGesture(Key.C, KeyModifiers.Control)));
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuPaste, designer.PasteCommand, gesture: new KeyGesture(Key.V, KeyModifiers.Control)));
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuDuplicate, designer.DuplicateCommand, gesture: new KeyGesture(Key.D, KeyModifiers.Control)));
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuDelete, designer.DeleteCommand, gesture: new KeyGesture(Key.Delete)));
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuMoveUp, designer.MoveUpCommand, gesture: new KeyGesture(Key.Up, KeyModifiers.Alt)));
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuMoveDown, designer.MoveDownCommand, gesture: new KeyGesture(Key.Down, KeyModifiers.Alt)));
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuMoveTo, designer.MoveToCommand, gesture: new KeyGesture(Key.M, KeyModifiers.Control)));
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuChooseParent, designer.ChooseParentCommand, gesture: new KeyGesture(Key.Escape)));
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuChooseAll, designer.ChooseAllCommand, gesture: new KeyGesture(Key.A, KeyModifiers.Control)));
		menu.Items.Add(new Separator());
		menu.Items.Add(table);

		// Only where the application keeps blocks
		Separator before = new Separator();
		MenuItem save = ElementMenu.Item(DesignerStrings.MenuSaveAsBlock, designer.SaveAsBlockCommand);
		menu.Items.Add(before);
		menu.Items.Add(save);

		void show()
		{
			before.IsVisible = save.IsVisible = designer.SavedBlocks is not null;
		}

		show();
		designer.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(designer.SavedBlocks))
			{
				show();
			}
		};

		return menu;
	}

	/// <summary>
	/// Makes an item of the kinds of element and the blocks, each inserting one with a command.
	/// </summary>
	/// <param name="designer">The designer, whose user's blocks it offers as they change.</param>
	/// <param name="name">The item's name.</param>
	/// <param name="command">The command, given what to insert.</param>
	/// <returns>The item.</returns>
	private static MenuItem Kinds(DocumentDesignerViewModel designer, string name, ICommand command)
	{
		MenuItem item = ElementMenu.Item(name);

		foreach ((NewElementKind Kind, string Name)? kind in ElementMenu.Offered)
		{
			item.Items.Add(kind is (NewElementKind value, string header) ? ElementMenu.Item(header, command, new NewElementSource(value)) : new Separator());
		}

		MenuItem blocks = ElementMenu.Item(DesignerStrings.ToolboxGroupBlocks);

		foreach ((NewElementKind kind, string block) in ElementMenu.OfferedBlocks)
		{
			blocks.Items.Add(ElementMenu.Item(block, command, new NewElementSource(kind)));
		}

		item.Items.Add(blocks);

		MenuItem saved = ElementMenu.Item(DesignerStrings.ToolboxGroupSaved);
		item.Items.Add(saved);

		void show()
		{
			saved.Items.Clear();

			foreach (ToolboxTileViewModel tile in designer.Toolbox.AllTiles.Where(tile => tile.Saved is not null))
			{
				saved.Items.Add(ElementMenu.Item(tile.Name, command, tile.Source));
			}

			saved.IsVisible = saved.Items.Count > 0;
		}

		show();
		designer.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(designer.SavedBlocks))
			{
				show();
			}
		};

		return item;
	}

	/// <summary>
	/// Makes an item.
	/// </summary>
	/// <param name="name">Its name, which a screen reader reads too.</param>
	/// <param name="command">Its command, or <see langword="null"/> for an item of others.</param>
	/// <param name="parameter">The command's parameter.</param>
	/// <param name="gesture">The key that does the same, shown beside it, or <see langword="null"/>.</param>
	/// <returns>The item.</returns>
	internal static MenuItem Item(string name, ICommand? command = null, object? parameter = null, KeyGesture? gesture = null)
	{
		// A name the user gave may have an underscore, which a header would take for an access key
		MenuItem item = new MenuItem { Header = name.Replace("_", "__", StringComparison.Ordinal), Command = command, CommandParameter = parameter, InputGesture = gesture };
		Avalonia.Automation.AutomationProperties.SetName(item, name);

		return item;
	}
}
