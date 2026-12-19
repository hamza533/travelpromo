# Case study: TravelPromo

**An AI marketing studio for travel agencies: one tour becomes branded Reels, posts, carousels and stories, reviewed by the team and published to Facebook and Instagram from one calendar.**

Designed and built by Hamza Alam Khan · [README](../README.md) · [Deployment runbook](deployment.md)

## The problem

Tour agencies need a steady stream of social content for every package, but rarely have a designer or video editor. Generic AI tools produce off-brand posts with stock footage that has nothing to do with the actual trip.

## What I built

A full product: a .NET 10 API, a Next.js studio, n8n workflows that orchestrate the AI and rendering steps, and Remotion renderers that draw every video and image with the agency's brand kit. Each campaign gives three concepts (Adventure, Luxury, Value) in up to four formats. The team reviews and requests revisions, schedules on a drag-and-drop calendar, and publishes to Facebook and Instagram, optionally as a paused paid ad. The product also has daily analytics from Meta, an opt-in WhatsApp inbox with an AI assistant, bring-your-own AI model, and an MCP connector so an agency's Claude or Cursor can draft posts with scoped access keys.

## Key decisions

- **The API owns every rule; n8n only orchestrates.** Workflows are visible and adjustable, and they report back through signed callbacks.
- **Footage follows the itinerary.** The AI lists the trip's stops in order, and every stock result and library item is ranked by meaning against each stop using embeddings.
- **Embeddings as a plain array column**, matched over at most 60 candidates, instead of switching the Postgres image for a vector extension and risking index corruption.
- **Spending is reserved before it happens.** Paid AI video clips are reserved against a monthly allowance before a round starts, so a round can't overspend; paid ads are always created paused.
- **Plain language in the UI**: a lint check fails the build on technical words in user-facing text.

## Challenges

- **Irrelevant stock footage** ("cones" bringing up ice cream): fixed with a minimum similarity score, with a strict word match as the fallback if the embedding step fails.
- **Rendering bottlenecks**: n8n queue mode with Redis and several renderers behind a least-connections load balancer.
- **Slow or overloaded models**: the main model gets one 30-second try, then a lighter model takes over with retries.
- **A provider retiring its video model mid-build** meant switching the AI clip provider behind the same reservation logic.
- **Meta needs publicly reachable media**: publishing URLs and in-app preview URLs are separated, so a tunnel going down never breaks previews.

## Results

- Two campaigns started together render side by side in about 3 minutes instead of about 6
- 147 xUnit tests across the domain and application layers, plus connector tests
- The MCP connector was tested end to end with a scripted MCP client

## Stack

.NET 10 (clean architecture, MediatR, FluentValidation, EF Core), PostgreSQL, Next.js 16 and React 19, TanStack Query, shadcn/ui, n8n with Redis, Gemini, Remotion, nginx, Meta Graph and Marketing APIs, WhatsApp Cloud API, TypeScript MCP server, Docker Compose.

## How it's delivered

Ships as Docker Compose with setup and deploy scripts and a step-by-step deployment runbook, so an agency can run it on a single server. Agencies can bring their own AI model key (OpenAI, Claude, Gemini, Mistral), encrypted and never exposed to the browser.
