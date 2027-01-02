# Jordnaer Design System Implementation Guide

## Overview

This document provides practical guidelines for using the Jordnaer (Mini Møder) design system based on the official `Mini Design Guide.pdf`.

**Philosophy**: Pragmatic and flexible. Use MudBlazor components, plain HTML, or CSS classes - whatever gets the job done efficiently while maintaining brand consistency. These are guidelines, not strict rules. Prioritize dev speed, maintainability, and good results.

## Color Palette

The palette is called Sommereng. It was chosen in [task 07](../tasks/07-color-palette.md) and replaces the colors in the PDF guide.

| Role | Hex | C# (`JordnaerPalette`) | CSS variable | Use it for |
|---|---|---|---|---|
| GLÆDE | `#F5B335` | `Joy` | `--color-glaede` | Cards, highlights and initials |
| RO | `#2F7D5B` | `Calm` | `--color-ro` | Main buttons and links |
| RO, lighter | `#E0F0E7` | `CalmLight` | `--color-ro-light` | Category labels |
| MØDE | `#22384F` | `Meeting` | `--color-moede` | Body text |
| MØDE, softer | `#4F6175` | `MeetingLight` | - | Labels and captions |
| MØDE red | `#A93A21` | `Accent` | `--color-moede-red` | Headings, quotes and payoffs |
| MØDE red, lighter | `#F9E4DD` | `AccentLight` | `--color-moede-red-light` | Category labels |
| OMSORG | `#FFF1D2` | `Care` | `--color-omsorg` | Bands and highlighted boxes |
| OMSORG, lighter | `#FFF8E8` | `CareLight` | - | Larger areas with longer text |
| LEG | `#7CC4E8` | `Play` | `--color-leg` | Cards and bands |
| LEG, lighter | `#E3F3FB` | `PlayLight` | `--color-leg-light` | Larger areas and filter chips |

`Success`, `Warning` and `ErrorRed` are for messages only.

### Rules

- **One main button per view**, in `Color.Primary` (RO). Other actions are outlined or plain text.
- **Yellow and light blue are never text colors.** Put MØDE text on top of them, never white.
- **White text only on RO, MØDE, the accent and the message colors.**
- **White is the page background.** Use OMSORG for bands and boxes, not whole pages.
- **Avatars** for people and groups use `InitialAvatar`. It shows the picture, or an initial on a brand color.
- **Don't hardcode brand colors.** Use `JordnaerPalette` in C# and Razor, and the CSS variables in stylesheets. Email
  clients don't support CSS variables, so emails use `JordnaerPalette` with `ToHex()`.

`JordnaerPaletteTests` fails if a text and background pair in the theme has a contrast below 4.5:1, or if `variables.css`
and `JordnaerPalette` disagree.

## Pages with a colored band

Pages where people browse start with `PageBand`: heading, one short sentence and the one thing people come for, such as
search fields. The styles are in `browse.css`. Full-strength color is only for these bands:

| Page | Color | `ColorClass` |
|---|---|---|
| Grupper | GLÆDE | `bg-glaede` |
| Søg | LEG | `bg-leg` |
| Opslag | OMSORG, with the heading in MØDE red | `bg-omsorg` |

The top bar has the same color behind the current link. Everywhere else, use a paler color, such as `PageHeader`'s.
Search fields go in a `search-bar`, and update the results as people type or choose. Put the results right below the
band, as `browse-card`s under a `browse-title`, and use `EmptyResult` when nothing matches. On a phone, the heading and the search fields must be visible without scrolling.

## Categories

- `CategorySelector` lets people choose categories, in search and in forms. Selected ones are navy with a check mark.
- `CategoryTags` shows the categories of a group, person or post.

Both get the icon and order from `CategoryStyle`, by name. `CategoryTags` also gets its color there, but is white in
`PageHeader`, where the colors would blend in. The unselected choices in `CategorySelector` all have the same color, so the
selected ones stand out. A new category looks like "Andet" and comes last until it's added to `CategoryStyle`.

A post is a speech bubble in the color of its first category.

## Pages with a colored header

Pages about one group or one person start with `PageHeader`: picture, name, short facts and buttons on a light brand
color across the full width. Groups are cream, and people are light blue (`page-header-leg`).

- Show one filled button, and at most one or two outlined ones. Put the rest in a `MudMenu` labelled "Flere valg".
- Put `page-columns` below the header, with `page-main` for the content and `page-side` for a narrow right column.
  Use `page-single` instead when there is nothing for a right column.
- Start each section with `<h2 class="page-section-title">`. Use space between sections instead of boxes, and
  `page-notice` for the one thing that needs attention.
- Leave out sections and facts that have no content.
- Lists of people to manage use `member-list`. Add `member-list-requests` when the people are waiting for an answer.

## Chat

The chat is a tool, not a page for browsing, so it has a white background and no `PageBand`. The styles are in `chat.css`,
where every rule must be limited to the chat, because the file is loaded on all pages.

- The chat fills the window, and only the list and the messages scroll. The height is set for `.mud-layout` in `chat.css`.
  Anything else in the layout, such as the cookie banner, takes its own room.
- From 960 px the list and the chat are side by side. Below that, CSS shows one of them, and an open chat hides the top bar.
- Your own messages are to the right in `PlayLight`, and others are to the left in `Care`. Both are a `bubble` with
  `bubble-text`, as posts are. The color comes from `--tint`.
- Messages sent close together share a picture and a time (`ChatMessageRun`), and a line with the date separates the days.
- Show days and times with `DanishTime`, as "9.24", "I går" or "22. dec.".
- In a conversation with a group, the person sees the group's name and square picture. Administrators see the person, with the
  group's name below. Everyone's name is shown above their messages.
- Unread chats have a bold last message and a dot. Screen readers hear "Ulæst".

## Typography

### Font Families

```css
--font-heading: 'Cherry Bomb One', cursive;
--font-body: 'Open Sans Light', sans-serif;
--font-body-bold: 'Open Sans Bold', sans-serif;
--font-body-medium: 'Open Sans Medium', sans-serif;
```

### Heading Styles

**Default Headings**
- Headings use the standard font by default
- Cherry Bomb One is **opt-in** for marketing pages and special emphasis

**Cherry Bomb One Headings (Optional)**
- Add the `.heading-green` or `.heading-blue` class when you want the fun brand font
- Letter spacing: `0.11em`, lowercase transform
- Best for short words and main headings on public-facing pages

```html
<h1 class="heading-green">find nye venner</h1>
<h2 class="heading-blue">lokal fællesskab</h2>
```

**Or just use MudBlazor directly with inline styles:**
```razor
<MudText Typo="Typo.h4" Style="@($"color: {JordnaerPalette.Accent}; font-family: 'Cherry Bomb One', cursive; letter-spacing: 0.11em;")">
    Din Profil
</MudText>
```

**Subheadings**
- Use `.subheading` or `.subheading-red` classes, or just style directly
- Letter spacing: `0.05em` is good for readability
- Color: MØDE blue or MØDE red

### Body Text

All body text automatically uses **Open Sans Light** with MØDE blue color.

```html
<p>This is standard body text in Open Sans Light.</p>
<p class="small-text">Small text or quote in brick red.</p>
```

### CSS Classes

```css
.font-cherry-bomb-one     /* Cherry Bomb One with correct spacing */
.font-open-sans-light     /* Open Sans Light */
.font-open-sans-bold      /* Open Sans Bold */
.font-open-sans-medium    /* Open Sans Medium */

.subheading               /* Subheading style (Open Sans + tracking) */
.subheading-red          /* Subheading in brick red */
.small-text              /* Small text in brick red */
```

## Creating Visual Variety

**Optional**: When you want visual interest on marketing/public pages, consider rotating heading colors across sections.

### Quick Ways to Add Color

**CSS Classes** (easiest):
```html
<h1 class="heading-green">overskrift 1</h1>
<h2 class="heading-blue">overskrift 2</h2>
```

**Inline Styles** (when you need more control):
```razor
<MudText Typo="Typo.h4" Style="@($"color: {JordnaerPalette.Accent};")">
    Section Title
</MudText>
```

**CSS variables** (plain HTML):
```html
<h2 style="color: var(--color-moede);">Simple heading</h2>
```

### Background Color Utilities

For headings with colored backgrounds:

```html
<h2 class="bg-heading-yellow">featured heading</h2>
<h3 class="bg-heading-green">secondary heading</h3>
<h4 class="bg-heading-blue">tertiary heading</h4>
```

For custom backgrounds:

```html
<div class="bg-glaede">Yellow background</div>
<div class="bg-ro">Green background</div>
<div class="bg-moede">Blue background</div>
<div class="bg-omsorg">Cream background</div>
<div class="bg-leg">Light blue background</div>
```

### Optional: Color Variety

If you want to add visual interest (especially on public pages), you can vary colors:
```html
<section>
  <h2 class="heading-green">første sektion</h2>
  <p>Content...</p>
</section>
<section>
  <h2 class="heading-blue">anden sektion</h2>
  <p>Content...</p>
</section>
```

**Note**: Multiple colors in one heading is only for the logo, but honestly, do what works.

## Visual Elements

### Separators

**MiniDivider** - For fun visual breaks (bee flight path dotted lines):
```razor
<MiniDivider Color="MiniDividerColor.Blue" Center Class="my-6" />
<MiniDivider Color="MiniDividerColor.Green" Center Class="my-6" />
```

**MudDivider** - For clean, simple separators:
```razor
<MudDivider Class="my-4" />
```

**Or just use whatever works:**
```html
<hr class="my-4" />
```

Use whichever fits your needs. MiniDivider adds brand personality, MudDivider is cleaner.

## Dialogs

Dialogs have a colored top with the title in the heading font. On phones they come up from the bottom.
The styles are in `css/dialogs.css` and apply to every `MudDialog`.

```razor
<MudDialog Class="dialog-people">
    <TitleContent>
        <DialogHeader Title="Skriv til Ida" PictureName="@user.DisplayName" PictureUrl="@user.ProfilePictureUrl" />
    </TitleContent>
    <DialogContent>
        <label class="dialog-field">
            <span>Besked</span>
            <textarea @bind="_message"></textarea>
        </label>
    </DialogContent>
    <DialogActions>
        <MudButton Variant="Variant.Outlined" Color="Color.Info">Annuller</MudButton>
        <MudButton Variant="Variant.Filled" Color="Color.Primary">Send</MudButton>
    </DialogActions>
</MudDialog>
```

- The class sets the color: none (cream) for groups and everything else, `dialog-people` (light blue) for people and
  `dialog-danger` (light red) for what is hard to undo.
- One filled button, last in the markup. It says what it does: "Slet opslag", not "Ja".
- Ask before something that is hard to undo with `DialogService.ConfirmAsync`, not `ShowMessageBox`.
- `MaxWidth.ExtraSmall` for questions and a few fields, `Small` for the rest and `Medium` for writing. Always `FullWidth`.

## Warmth & Interactions (Optional)

We have some nice-to-have interactive effects already set up:
- Buttons have smooth hover effects
- Cards can use `.warm-shadow` class for soft shadows

Feel free to use these utility classes when they help:
```css
.warm-shadow          /* Soft shadow with brand green tint */
.warm-rounded         /* Friendly 12px border radius */
.warm-spacing         /* Consistent 1.5rem bottom margin */
```

But don't stress about it - MudBlazor's defaults usually look fine.

## Practical Examples

### Colors in MudBlazor

```razor
@using Jordnaer.Features.Theme

<!-- Main button -->
<MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled" Color="Color.Primary">
    Gem
</MudButton>

<!-- Section heading with brand color -->
<MudText Typo="Typo.h4"
         Style="@($"color: {JordnaerPalette.Accent}; font-family: 'Cherry Bomb One', cursive; letter-spacing: 0.11em;")">
    Din Profil
</MudText>

<!-- Or keep it simple -->
<MudText Typo="Typo.h5" Style="@($"color: {JordnaerPalette.Meeting};")">
    Section Title
</MudText>
```

### Plain HTML Works Too

```html
<button type="submit" class="account-button-primary">Log ind</button>
<h1 class="heading-green">velkommen</h1>
```

Use whatever approach makes sense for your component.

## Accessibility

**Important**: Keep text readable!

✅ **Good contrast combinations**:
- MØDE navy, MØDE red or RO green on white
- MØDE navy on yellow, cream or light blue
- White on RO green or MØDE navy

❌ **Bad contrast** (avoid):
- Yellow, cream or light blue text
- White text on yellow, cream or light blue

## Quick Guidelines

When building features, keep in mind:

**Must Do**:
- Use readable text colors (MØDE blue or red for body text)
- Maintain decent contrast ratios for accessibility

**Nice to Have**:
- Use brand colors for visual interest on public pages
- Add MiniDividers for fun visual breaks
- Keep spacing consistent
- Make it feel warm and friendly

**Don't Worry About**:
- Being pixel-perfect
- Memorizing all the CSS classes
- Using every utility class
- Strict color rotation rules

**When in doubt**: Use MudBlazor defaults and add brand colors where they make sense.

## Resources

- **Design Guide**: `docs/Mini Design Guide.pdf`
- **Color Palette**: `src/web/Jordnaer/Features/Theme/JordnaerPalette.cs`
- **CSS Variables**: `src/web/Jordnaer/wwwroot/css/variables.css`
- **Fonts**: `src/web/Jordnaer/wwwroot/css/fonts.css`
- **Task Documentation**: `tasks/01-warmer-ui-ux.md`
