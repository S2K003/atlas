# Atlas.Modules.Scenarios

Owns: scenario definitions, scheduled events, failure rules
(`docs/DOMAIN_SPEC.md` "Scenario Model"). Pure data plus a persistence
facade — no knowledge of any concrete entity type (that's
`Atlas.Modules.Simulation`'s job; see `EntityInitialCondition`'s doc
comment for why the dependency runs that direction).

Populated in **Stage 4** (Scenario System):

- `Scenario`, `EntityInitialCondition`, `ScheduledEvent`/`ScheduledEventAction`
  — the model.
- `BuiltInScenarios` — the 10 named scenarios `ROADMAP.md` calls for.
  Four (Normal Day, Power Grid Failure, Heatwave, Unknown Failure) are
  fully modeled using the one entity type that exists so far
  (PowerPlant). The other six are registered with real names/
  descriptions/objectives but empty initial conditions — they need
  entity types (Hospital, TrafficSignal, PaymentGateway, ...) that
  don't exist yet. See `BuiltInScenarios`'s doc comment.
- `IScenarioRepository` / `Infrastructure/ScenarioRepository` — combines
  the built-in catalog (code) with custom, user-saved scenarios
  (EF-persisted, schema `scenarios`, JSONB — `ScenariosDbContext`).

`Atlas.Modules.Simulation.ScenarioRunner` is what actually turns a
`Scenario` into a running `SimulationWorld` — this module only defines
and stores scenarios, it never runs one itself.
