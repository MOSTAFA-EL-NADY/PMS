# ExamAI UI Structure – for FigJam (generate_diagram)

Use this with the **Figma MCP** in Cursor: ask the agent to run **generate_diagram** with the Mermaid below to create a FigJam board in your Figma account.

## Mermaid (flowchart)

```mermaid
flowchart TB
    subgraph App["App Shell - min-h-screen flex"]
        Sidebar["Sidebar (w-64/w-72)"]
        Main["Main Content - flex-1 overflow-auto"]
    end

    subgraph SidebarContent["Sidebar structure"]
        Logo["Logo / Brand"]
        Nav["Nav list (vertical)"]
        User["User / Profile"]
    end

    subgraph MainContent["Main area"]
        PageHeader["Page title (text-2xl/3xl)"]
        Sections["Sections - gap-6"]
    end

    subgraph Section["Section pattern"]
        SectionTitle["Section title (text-xl)"]
        Grid["Grid - gap-4/gap-6"]
    end

    subgraph Card["Card - rounded-lg shadow p-4/p-6"]
        CardTitle["Card title (text-lg)"]
        CardBody["Body / list"]
        CardAction["Button (primary/outline)"]
    end

    App --> Sidebar
    App --> Main
    Sidebar --> SidebarContent
    Main --> PageHeader
    Main --> Sections
    Sections --> Section
    Section --> Grid
    Grid --> Card
```

## Alternative: UI component hierarchy (flowchart)

```mermaid
flowchart LR
    subgraph Layout["Layout system"]
        L1[flex min-h-screen]
        L2[Sidebar + Main row]
        L3[grid gap-4/6]
    end

    subgraph Typography["Typography scale"]
        T1[text-5xl/3xl - Display]
        T2[text-xl/2xl - Sections]
        T3[text-base/sm - Body]
    end

    subgraph Components["Components"]
        C1[Cards: rounded shadow]
        C2[Buttons: primary/outline]
        C3[Sidebar: nav list]
    end

    Layout --> Components
    Typography --> Components
```

---

## How to create the FigJam diagram in your Figma account

1. **In Cursor** (with Figma MCP connected):  
   Say: *"Use the Figma MCP generate_diagram tool to create a FigJam diagram from this Mermaid flowchart: [paste one of the Mermaid blocks above]."*

2. **In Claude Code** (if you use it):  
   Same prompt; the agent can call `generate_diagram` and the diagram will be created in your Figma/FigJam account.

3. **In Figma:**  
   You can also paste the Mermaid into a FigJam board using a Mermaid-enabled Figma plugin if available.

Result: you get a FigJam board that documents ExamAI’s layout system, sidebar structure, grid, and card/button patterns in your account.
