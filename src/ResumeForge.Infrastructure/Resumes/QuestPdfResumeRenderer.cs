using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ResumeForge.Application.Profiles;
using ResumeForge.Application.Resumes;
using ResumeForge.Domain.Resumes;

namespace ResumeForge.Infrastructure.Resumes;

/// <summary>
/// Draws a resume as a one-column, ATS-friendly PDF (real text, no tables or images, so applicant
/// tracking systems can read it). Both templates share one layout; they differ in styling.
/// </summary>
internal sealed class QuestPdfResumeRenderer : IResumePdfRenderer
{
    static QuestPdfResumeRenderer()
    {
        // QuestPDF is free under its Community license for individuals and organizations with
        // under $1M annual revenue — see https://www.questpdf.com/license/.
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private sealed record Style(string Accent, bool CenteredHeader, bool UppercaseHeadings, float NameSize);

    private static readonly Style Classic = new("#000000", CenteredHeader: true, UppercaseHeadings: true, NameSize: 22);
    private static readonly Style Modern = new("#1F4E79", CenteredHeader: false, UppercaseHeadings: false, NameSize: 26);

    public byte[] Render(ResumeDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var style = document.Template == ResumeTemplate.Modern ? Modern : Classic;
        var p = document.Content;

        return Document.Create(container => container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(0.6f, Unit.Inch);
                page.DefaultTextStyle(t => t.FontSize(10).LineHeight(1.25f).FontColor(Colors.Grey.Darken4));

                page.Content().Column(col =>
                {
                    col.Spacing(4);
                    Header(col, p, style);

                    if (!string.IsNullOrWhiteSpace(p.Summary))
                    {
                        Section(col, "Summary", style);
                        col.Item().Text(p.Summary);
                    }

                    if (p.WorkExperiences.Count > 0)
                    {
                        Section(col, "Experience", style);
                        foreach (var job in p.WorkExperiences)
                        {
                            col.Item().PaddingTop(4).Row(row =>
                            {
                                row.RelativeItem().Text(t =>
                                {
                                    t.Span(job.JobTitle).Bold();
                                    t.Span($" — {job.Employer}");
                                    if (!string.IsNullOrEmpty(job.Location)) { t.Span($", {job.Location}").FontColor(Colors.Grey.Darken1); }
                                });
                                row.AutoItem().Text(job.Period).FontColor(Colors.Grey.Darken1);
                            });
                            foreach (var bullet in job.Bullets)
                            {
                                Bullet(col, bullet.Text);
                            }
                        }
                    }

                    if (p.Skills.Count > 0)
                    {
                        Section(col, "Skills", style);
                        foreach (var group in p.Skills.GroupBy(s => s.Category ?? ""))
                        {
                            col.Item().Text(t =>
                            {
                                if (group.Key.Length > 0) { t.Span($"{group.Key}: ").Bold(); }
                                t.Span(string.Join(", ", group.Select(s => s.Name)));
                            });
                        }
                    }

                    if (p.Educations.Count > 0)
                    {
                        Section(col, "Education", style);
                        foreach (var e in p.Educations)
                        {
                            col.Item().Row(row =>
                            {
                                row.RelativeItem().Text(t =>
                                {
                                    t.Span(e.Institution).Bold();
                                    var detail = string.Join(", ", new[] { e.Degree, e.FieldOfStudy }.Where(v => !string.IsNullOrEmpty(v)));
                                    if (detail.Length > 0) { t.Span($" — {detail}"); }
                                });
                                row.AutoItem().Text(Range(e.Start, e.End)).FontColor(Colors.Grey.Darken1);
                            });
                        }
                    }

                    if (p.Certifications.Count > 0)
                    {
                        Section(col, "Certifications", style);
                        foreach (var c in p.Certifications)
                        {
                            col.Item().Row(row =>
                            {
                                row.RelativeItem().Text(t =>
                                {
                                    t.Span(c.Name).Bold();
                                    if (!string.IsNullOrEmpty(c.Issuer)) { t.Span($" — {c.Issuer}"); }
                                });
                                row.AutoItem().Text(Month(c.Issued)).FontColor(Colors.Grey.Darken1);
                            });
                        }
                    }

                    if (p.Projects.Count > 0)
                    {
                        Section(col, "Projects", style);
                        foreach (var project in p.Projects)
                        {
                            col.Item().PaddingTop(2).Text(t =>
                            {
                                t.Span(project.Name).Bold();
                                if (!string.IsNullOrEmpty(project.Url)) { t.Span($"  {project.Url}").FontColor(Colors.Grey.Darken1); }
                            });
                            if (!string.IsNullOrEmpty(project.Description)) { col.Item().Text(project.Description); }
                        }
                    }
                });

                page.Footer().AlignRight().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8).FontColor(Colors.Grey.Medium));
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            }))
            .WithMetadata(new DocumentMetadata { Title = $"{p.FullName} — Resume", Author = p.FullName, Creator = "ResumeForge" })
            .GeneratePdf();
    }

    private static void Header(ColumnDescriptor col, ProfileView p, Style style)
    {
        var contact = string.Join("  ·  ",
            new[] { p.Email, p.Phone, p.Location, p.LinkedInUrl, p.WebsiteUrl }.Where(v => !string.IsNullOrWhiteSpace(v)));

        void Align(TextBlockDescriptor t) { if (style.CenteredHeader) { t.AlignCenter(); } }

        var name = col.Item().Text(p.FullName).FontSize(style.NameSize).Bold().FontColor(style.Accent);
        Align(name);
        if (!string.IsNullOrWhiteSpace(p.Headline)) { Align(col.Item().Text(p.Headline).FontSize(12)); }
        if (contact.Length > 0) { Align(col.Item().Text(contact).FontSize(9).FontColor(Colors.Grey.Darken1)); }
    }

    private static void Section(ColumnDescriptor col, string title, Style style)
    {
        col.Item().PaddingTop(10).Text(style.UppercaseHeadings ? title.ToUpperInvariant() : title)
            .FontSize(11).Bold().FontColor(style.Accent).LetterSpacing(style.UppercaseHeadings ? 0.05f : 0);
        col.Item().LineHorizontal(style.UppercaseHeadings ? 0.75f : 1.5f).LineColor(style.Accent);
    }

    private static void Bullet(ColumnDescriptor col, string text) =>
        col.Item().PaddingLeft(8).Row(row =>
        {
            row.ConstantItem(10).Text("•");
            row.RelativeItem().Text(text);
        });

    private static string Month(DateOnly? d) => d?.ToString("MMM yyyy", CultureInfo.InvariantCulture) ?? "";

    private static string Range(DateOnly? start, DateOnly? end) =>
        string.Join(" – ", new[] { Month(start), Month(end) }.Where(v => v.Length > 0));
}
