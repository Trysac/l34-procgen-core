# Generators

| Generator | What it makes | Invariant checked |
|---|---|---|
| [`maze.backtracker`](maze.backtracker.md) | Depth-first carving with an explicit stack: long, winding corridors and few dead ends. | Spanning tree at braid 0: passages = cells − 1, one connected region. |
| [`maze.prim`](maze.prim.md) | Grows the maze from a random frontier cell: many short dead ends, a 'bushy' look. | Spanning tree at braid 0. |
| [`maze.kruskal`](maze.kruskal.md) | Shuffles every wall and removes it when it joins two different sets (union-find). | Spanning tree at braid 0. |
| [`maze.wilson`](maze.wilson.md) | Samples uniformly among all spanning trees (verified with a χ² test on 3×3). | Spanning tree at braid 0; uniform distribution. |
| [`maze.eller`](maze.eller.md) | Row by row with set labels: memory O(w), suitable for endless mazes. | Spanning tree at braid 0; memory O(w). |
| [`maze.growing_tree`](maze.growing_tree.md) | Generalises backtracker and Prim: `mix` picks the newest, a random or the oldest active cell. | Spanning tree at braid 0. |
| [`cave.cellular`](cave.cellular.md) | Random fill, birth/survive smoothing steps, then only the largest 4-connected region is kept. | One connected floor region; solid border. |
| [`terrain.fbm`](terrain.fbm.md) | Value noise in Q16 fixed point with a smoothstep fade, summed over octaves; heights become biomes through thresholds. | Heights in [0, 65535]; every cell has a biome. |
| [`path.td_route`](path.td_route.md) | Budgeted depth-first search for a route with length and turn limits that never touches itself, plus up to two branches and build slots. | Route from every spawn to the goal; length and turns within range; no self-contact in the 4-neighbourhood. |
| [`dungeon.bsp`](dungeon.bsp.md) | Binary space partition into leaves, one room per leaf, siblings joined by L-shaped or straight corridors. | All rooms reachable; no overlaps. |
| [`dungeon.graph`](dungeon.graph.md) | Rooms placed by rejection sampling, exact integer Delaunay, MST plus loops, then start / boss / key / treasure tags. | Graph = Delaunay MST + loops; boss at maximum distance from start; key reachable before the boss doors. |
| [`wfc.tiled`](wfc.tiled.md) | Wave function collapse over socket rules with a trail-based backtracker; contradictions are reported, never hidden. | Every neighbour pair satisfies the socket rules, or status `contradiction`. |
| [`building.floorplan`](building.floorplan.md) | A hall spine from the entrance, rooms packed along it per floor, stairs aligned across floors; returns module placements. | Every room reachable from the entrance; stairs aligned; windows only on exterior walls. |
