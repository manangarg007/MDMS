using System.Text;

namespace MDMS.Web.Services;

public sealed record CsvFileRecord(int RowNumber, IReadOnlyList<string> Fields);

public sealed record CsvFileParseError(int RowNumber, string Message);

public sealed record CsvFileParseResult(
    IReadOnlyList<CsvFileRecord> Records,
    IReadOnlyList<CsvFileParseError> Errors);

public static class CsvFileParser
{
    public static CsvFileParseResult Parse(string content)
    {
        var records = new List<CsvFileRecord>();
        var errors = new List<CsvFileParseError>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var afterQuote = false;
        var rowNumber = 1;
        var recordHasContent = false;

        for (var index = 0; index < content.Length; index++)
        {
            var character = content[index];
            if (inQuotes)
            {
                if (character == '"')
                {
                    if (index + 1 < content.Length && content[index + 1] == '"')
                    {
                        field.Append('"');
                        index++;
                    }
                    else
                    {
                        inQuotes = false;
                        afterQuote = true;
                    }
                }
                else
                {
                    field.Append(character);
                    if (character == '\n') rowNumber++;
                }

                continue;
            }

            if (afterQuote && character is not ',' and not '\r' and not '\n' && !char.IsWhiteSpace(character))
            {
                errors.Add(new(rowNumber, "Unexpected character after a quoted field."));
                afterQuote = false;
            }

            if (character == '"' && field.Length == 0 && !afterQuote)
            {
                inQuotes = true;
                recordHasContent = true;
            }
            else if (character == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
                afterQuote = false;
                recordHasContent = true;
            }
            else if (character is '\r' or '\n')
            {
                if (character == '\r' && index + 1 < content.Length && content[index + 1] == '\n') index++;
                fields.Add(field.ToString());
                if (recordHasContent || fields.Any(value => value.Length > 0))
                {
                    records.Add(new(rowNumber, fields.ToArray()));
                }
                fields.Clear();
                field.Clear();
                afterQuote = false;
                recordHasContent = false;
                rowNumber++;
            }
            else
            {
                field.Append(character);
                if (!char.IsWhiteSpace(character)) recordHasContent = true;
            }
        }

        if (inQuotes)
        {
            errors.Add(new(rowNumber, "Quoted field was not closed before the end of the file."));
        }

        fields.Add(field.ToString());
        if (recordHasContent || fields.Any(value => value.Length > 0))
        {
            records.Add(new(rowNumber, fields.ToArray()));
        }

        return new(records, errors);
    }
}
