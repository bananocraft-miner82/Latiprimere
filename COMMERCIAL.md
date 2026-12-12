# Commercial Licence

Latiprimere is free under the [Community Licence](LICENSE) for small
organisations, individuals, non-profits and education (for their not-for-profit
or educational work), open-source projects, evaluation and development, and
indirect use. Section 1 of the licence gives the exact conditions.

## Who needs a Commercial Licence

Everyone who uses Latiprimere and doesn't meet any of the conditions in section
1 of the [Community Licence](LICENSE).

The most common case is an organisation whose annual gross revenue, including
its affiliates, was US$1,000,000 or more in its most recent financial year, and
that uses Latiprimere in production. Production means any use except evaluating
Latiprimere or developing and testing software with it. For example:

- running Latiprimere, or software that includes it, in the organisation's own
  operations;
- distributing software that includes Latiprimere to customers or others,
  whether for payment or free of charge;
- providing a service that uses Latiprimere.

Such an organisation still doesn't need a Commercial Licence if another
condition in section 1 applies to it. For example, if it's a non-profit, school
or university using Latiprimere for that work (1b), if it uses Latiprimere in a
project published under an open-source licence (1c), or if it only uses a
product made by someone else that includes Latiprimere (1e).

An organisation that stops meeting a condition it relied on, for example
because its revenue reaches the limit, has 90 days to get a Commercial Licence.
After that, only the rights under the condition it no longer meets end. Any
other condition it still meets keeps applying, so evaluating Latiprimere and
developing with it stay free (1d). For versions of Latiprimere released under
version 1.0 of the Community Licence, the copyright holder confirms that the
same applies.

The Community Licence that applies is always the one that comes with the
version of Latiprimere you use, in that version's LICENSE file. A later version
may come with a different Community Licence, but that doesn't change the
licence of a version you already have. So if you stop meeting a condition, or
your Commercial Licence ends, each version you use falls back on its own
Community Licence.

If you rely on the revenue limit, or on indirect use (1e), using Latiprimere
confirms that you meet it. Section 1 of the Community Licence says how that can
be checked, and that an organisation that needed a Commercial Licence pays for
the period it went without.

**One licence covers one legal entity.** In a group, the revenue limit counts
the whole group, but each legal entity in it that uses Latiprimere in
production needs its own licence. A legal entity or individual that only uses a
product of another legal entity in the group that includes Latiprimere, and
doesn't use Latiprimere's programming interfaces itself, doesn't need its own
licence for that.

**For business use only.** The Commercial Licence is for organisations and
individuals buying for their business, not for consumers. An individual using
Latiprimere for themselves, rather than for a business, is covered by the
Community Licence.

On this page, "you" means the legal entity or individual that buys the licence.

## Price

**US$250, €225 or £190 per legal entity, per year.**

Prices are shown in euros in the eurozone, pounds in the UK and US dollars
elsewhere, but you can pay in any of the three.

Prices exclude VAT and sales tax, which are added at checkout where they apply.

## What it gives you

- **Production use** for organisations of any size.
- **Every developer and product** in the legal entity.
- **All updates** while the licence is active, including new major versions.
- **Email support** at support@latiprimere.com, as well as GitHub issues. We aim
  to reply within 3 business days in the Netherlands (Monday to Friday, except
  Dutch public holidays). This is a goal, not a commitment. Support covers
  questions about using Latiprimere. It doesn't include writing, reviewing or
  debugging your own code, or help on site.
- **Invoice and VAT handled for you.**
- **Nothing sent to us.** Latiprimere runs on your systems. It collects no usage
  data and sends nothing to us.
- **Your name stays private.** We name you as a customer, or use your name or
  logo, only with your written consent. An email is enough.
- **A licence file,** `Latiprimere.lic`, for each year. It stops the licence
  reminder in your builds (below).

## The licence reminder in your builds

When you build an application that uses Latiprimere, the build looks for a
licence. If it finds none, it shows a warning with a link to this page. The
warning never stops a build, and the check runs only on your machine: nothing
is sent to us.

- **With a Commercial Licence,** put `Latiprimere.lic` in your project's folder,
  or in any folder above it, such as your repository's root. In CI, put the
  file's contents in an environment variable named `LatiprimereLicense`,
  stored as a secret. Keep the file out of source control, and replace it each
  year when the licence renews. An expired file still works for 30 days.
- **With the Community Licence,** add one line to your project, or to a
  `Directory.Build.props` for a whole solution:
  `<LatiprimereLicense>Community</LatiprimereLicense>`.

The reminder doesn't change what either licence allows. After a Commercial
Licence ends, you'll see it again when you build security updates for copies
you've already shipped, which you may still do.

Everyone, with either licence, can use [GitHub
issues](https://github.com/bananocraft-miner82/Latiprimere/issues) and the
documentation at [latiprimere.com](https://latiprimere.com), which is still
being written.

## Shipping Latiprimere in your products

You may ship Latiprimere as part of your own products and services, and your
customers may use it as part of them. You may not ship it on its own.

You may ship it as part of a library, SDK or other development tool, and let
the people who use it call Latiprimere's programming interfaces through it.
People who use Latiprimere through your library or SDK in production need a
Commercial Licence of their own, unless the Community Licence covers them.

You may say that your products or services include Latiprimere. The licence
doesn't otherwise let you use the Latiprimere name or logo.

If we have reasonable grounds to believe that one of your affiliates, or a
recipient of your products, uses Latiprimere in production through you without
its own licence, we may ask you for reasonable evidence, or have an independent
accountant check. The check is at our cost, unless it shows a licence was
needed. Then you pay the fees for each entity that needed its own licence, for
the period it went without.

## Third-party components

Latiprimere depends on packages that others publish under their own licences,
such as PDFium. They come with Latiprimere, for example as dependencies of its
packages on nuget.org, but they aren't part of it. Their own licences apply to
them, and the Commercial Licence doesn't change those licences. Its warranty
doesn't cover them. Each package lists them, with their licences, in
`THIRD-PARTY-NOTICES.txt`.

## Renewal

A licence lasts a year, and renews each year until you cancel it.

**You agree to renewal when you buy.** The checkout says that the licence
renews automatically each year, at the price then in force, and asks you to
agree to that before you pay.

**We remind you before each renewal.** At least 30 days before your licence
renews, we, or Paddle on our behalf, email you at the address you gave at
checkout. The email gives the renewal date, the amount that will be charged,
and how to cancel. It also tells you of any change to the price or the terms
for the coming year.

**You can cancel at any time** before the end date, at Paddle (through the link
in your receipt or the reminder) or by email to
[sales@latiprimere.com](mailto:sales@latiprimere.com). The licence then ends on
that date, and isn't charged again.

If a renewal payment fails, you have 30 days to pay before the licence ends.
These 30 days are separate from the 90 days for organisations that stop meeting
a condition of the Community Licence: when a Commercial Licence ends, you don't
get a new period of 90 days.

We may change the price, or the terms, for a later year by telling you at least
30 days before it starts. If you don't cancel before then, the new price or
terms apply from the start of that year. We may also decide not to renew your
licence, by telling you at least 30 days before the end date.

When a licence ends, stop using Latiprimere in production, and stop shipping it
in new copies of your products. Copies you've already shipped can stay with
your customers. You can keep shipping them Latiprimere's security updates, for
as long as the [security policy](SECURITY.md#supported-versions) supports their
version. Evaluation and development stay free under the Community Licence.

## Refunds

If a licence isn't right for you, ask for a refund within 30 days of paying for
it, whether you bought it or it renewed. The licence then ends immediately.

## Warranty and liability

- **Warranty.** For 30 days after you buy, Latiprimere works materially as its
  documentation describes, for the version you use. If it doesn't and we can't
  repair or replace it within a reasonable time, you may end the licence, and
  we refund the fees for the current year.
- **Liability** is capped at the fees you paid, or have to pay, in the 12
  months before the claim, and doesn't cover indirect losses, such as lost
  profits or lost data. Neither limit applies to damage caused by intent or
  deliberate recklessness, or to any liability that the law doesn't allow to be
  limited.
- **No indemnity.** We don't defend you, or pay for you, against claims by
  others, including claims that Latiprimere infringes their intellectual
  property.
- **Not for high-risk uses.** Latiprimere isn't designed for uses where a
  failure could lead to death, injury or serious damage. You're responsible for
  any such use.

## The terms

The full terms are in [COMMERCIAL-TERMS.md](COMMERCIAL-TERMS.md), version 1.0
of December 2026. They're a Cover Page to the [Common Paper Software License
Agreement Standard Terms, Version
1.1](https://commonpaper.com/standards/software-license-agreement/1.1), with the
changes the Cover Page lists.

- **Law and courts:** Dutch law applies, and disputes go to the Rechtbank
  Zeeland-West-Brabant, the Netherlands.
- **Language:** the terms are in English. A translation is for convenience
  only.

Where this page and the terms differ, the full terms apply.

## How to get one

Commercial Licences aren't on sale yet. They will be sold from Latiprimere's
first stable release (1.0), at [latiprimere.com](https://latiprimere.com)
through Paddle, which acts as the seller: it takes the payment, issues the
invoice, and handles VAT and sales tax. Paddle's own buyer terms, which you
accept at checkout, cover the payment.

The licence itself is granted by Jonathan Price, trading as Prodigy Software
Solutions, a sole proprietorship (*eenmanszaak*) registered with the
Netherlands Chamber of Commerce (KvK) under number [number], in Rucphen, the
Netherlands.

Until then, to ask about a licence, or about anything else in the licence,
email [sales@latiprimere.com](mailto:sales@latiprimere.com).

If you want to contribute to Latiprimere (see [CLA.md](CLA.md)), you can use the
same address.
