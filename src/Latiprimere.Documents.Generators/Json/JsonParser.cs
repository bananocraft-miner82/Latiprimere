using System;
using System.Globalization;
using System.Text;

namespace Latiprimere.Documents.Generators.Json;

/// <summary>
/// Reads JSON, strictly, no deeper than the 64 levels a template is read to (ADR 0079, T6).
/// </summary>
internal sealed class JsonParser
{
	/// <summary>The deepest it reads.</summary>
	private const int MaxDepth = 64;

	/// <summary>The text.</summary>
	private readonly string text;

	/// <summary>Where it has read to.</summary>
	private int position;

	/// <summary>
	/// Initialises a new instance of the <see cref="JsonParser"/> class.
	/// </summary>
	/// <param name="text">The text.</param>
	private JsonParser(string text)
	{
		this.text = text;
	}

	/// <summary>
	/// Reads JSON.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>Its value.</returns>
	/// <exception cref="FormatException">It isn't JSON, or is too deep.</exception>
	public static JsonNode Parse(string text)
	{
		JsonParser parser = new JsonParser(text);

		// A byte order mark may start the file
		if (text.Length > 0 && text[0] == '﻿')
		{
			parser.position = 1;
		}

		JsonNode value = parser.Value(0);
		parser.SkipSpace();

		return parser.position == text.Length ? value : throw parser.Error("text after the value");
	}

	/// <summary>
	/// Reads a value.
	/// </summary>
	private JsonNode Value(int depth)
	{
		if (depth > JsonParser.MaxDepth)
		{
			throw this.Error($"more than {JsonParser.MaxDepth} levels deep");
		}

		this.SkipSpace();

		if (this.position >= this.text.Length)
		{
			throw this.Error("the end, where a value should be");
		}

		switch (this.text[this.position])
		{
			case '{':
				return this.Object(depth);

			case '[':
				return this.Array(depth);

			case '"':
				return new JsonNode(JsonNodeKind.String, this.String());

			default:
				return this.Literal();
		}
	}

	/// <summary>
	/// Reads an object.
	/// </summary>
	private JsonNode Object(int depth)
	{
		JsonNode node = new JsonNode(JsonNodeKind.Object);
		this.position++;
		this.SkipSpace();

		if (this.Take('}'))
		{
			return node;
		}

		do
		{
			this.SkipSpace();

			if (this.position >= this.text.Length || this.text[this.position] != '"')
			{
				throw this.Error("something other than a property's name");
			}

			string name = this.String();
			this.SkipSpace();

			if (!this.Take(':'))
			{
				throw this.Error("no colon after a property's name");
			}

			node.Members.Add(new System.Collections.Generic.KeyValuePair<string, JsonNode>(name, this.Value(depth + 1)));
			this.SkipSpace();
		}
		while (this.Take(','));

		return this.Take('}') ? node : throw this.Error("an object not closed");
	}

	/// <summary>
	/// Reads an array.
	/// </summary>
	private JsonNode Array(int depth)
	{
		JsonNode node = new JsonNode(JsonNodeKind.Array);
		this.position++;
		this.SkipSpace();

		if (this.Take(']'))
		{
			return node;
		}

		do
		{
			node.Items.Add(this.Value(depth + 1));
			this.SkipSpace();
		}
		while (this.Take(','));

		return this.Take(']') ? node : throw this.Error("an array not closed");
	}

	/// <summary>
	/// Reads a string.
	/// </summary>
	private string String()
	{
		StringBuilder value = new StringBuilder();
		this.position++;

		while (this.position < this.text.Length)
		{
			char character = this.text[this.position++];

			if (character == '"')
			{
				return value.ToString();
			}

			if (character < ' ')
			{
				throw this.Error("a control character in a string");
			}

			if (character != '\\')
			{
				value.Append(character);

				continue;
			}

			if (this.position >= this.text.Length)
			{
				break;
			}

			char escaped = this.text[this.position++];

			switch (escaped)
			{
				case '"':
				case '\\':
				case '/':
					value.Append(escaped);
					break;

				case 'b':
					value.Append('\b');
					break;

				case 'f':
					value.Append('\f');
					break;

				case 'n':
					value.Append('\n');
					break;

				case 'r':
					value.Append('\r');
					break;

				case 't':
					value.Append('\t');
					break;

				case 'u' when this.position + 4 <= this.text.Length
					&& int.TryParse(this.text.Substring(this.position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code):
					value.Append((char)code);
					this.position += 4;
					break;

				default:
					throw this.Error("an escape that isn't JSON's");
			}
		}

		throw this.Error("a string not closed");
	}

	/// <summary>
	/// Reads a number, <c>true</c>, <c>false</c> or <c>null</c>.
	/// </summary>
	private JsonNode Literal()
	{
		int start = this.position;

		while (this.position < this.text.Length && (char.IsLetterOrDigit(this.text[this.position]) || this.text[this.position] is '-' or '+' or '.'))
		{
			this.position++;
		}

		string literal = this.text.Substring(start, this.position - start);

		if (literal is "true" or "false" or "null"
			|| (literal.Length > 0 && double.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out _) && (char.IsDigit(literal[0]) || literal[0] == '-')))
		{
			return new JsonNode(JsonNodeKind.Other, literal);
		}

		this.position = start;

		throw this.Error("something that isn't a value");
	}

	/// <summary>
	/// Skips white space.
	/// </summary>
	private void SkipSpace()
	{
		while (this.position < this.text.Length && this.text[this.position] is ' ' or '\t' or '\r' or '\n')
		{
			this.position++;
		}
	}

	/// <summary>
	/// Takes a character, if it is next.
	/// </summary>
	private bool Take(char character)
	{
		if (this.position < this.text.Length && this.text[this.position] == character)
		{
			this.position++;

			return true;
		}

		return false;
	}

	/// <summary>
	/// Makes the exception for what was found, saying where.
	/// </summary>
	private FormatException Error(string found)
	{
		int line = 1;
		int column = 1;

		for (int index = 0; index < this.position && index < this.text.Length; index++)
		{
			if (this.text[index] == '\n')
			{
				line++;
				column = 1;
			}
			else
			{
				column++;
			}
		}

		return new FormatException($"{found}, at line {line}, column {column}");
	}
}
