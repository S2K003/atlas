# NOVA Domain Specification

Reference detail for modeling each bounded context. Read the relevant
section before building that module. Do not treat these as literal class
definitions to transcribe — apply proper domain modeling (see
`CLAUDE.md`); these lists are the raw material, not the design.

## Energy

**Entities**: PowerPlant, SolarFarm, WindFarm, PowerGrid, Substation,
BatteryStorage, EVChargingStation, Building

**Properties**: capacity, current generation, current consumption,
health, status, geographic position, dependencies

**Events**: PowerGenerated, PowerDemandChanged, PowerFailure,
GridOverload, SubstationFailure, BatteryActivated, PowerRestored

## Transport

**Entities**: Train, TrainStation, Bus, BusStation, Taxi, Road,
TrafficSignal, Airport, MetroLine

**Properties**: location, capacity, occupancy, speed, route, status,
energy consumption

**Events**: VehicleStarted, VehicleArrived, VehicleDelayed,
VehicleBreakdown, RoadClosed, TrafficIncreased, StationOverloaded

## Healthcare

**Entities**: Hospital, EmergencyDepartment, Ambulance, Patient, Doctor,
MedicalResource

**Metrics**: capacity, occupancy, emergency wait time, available beds,
available ambulances, resource availability

**Events**: PatientArrived, PatientDischarged, HospitalOverloaded,
AmbulanceDispatched, AmbulanceArrived, EmergencyAlert

## Commerce

**Entities**: Store, Warehouse, Bank, PaymentGateway, Customer, Order,
DeliveryVehicle

**Events**: OrderCreated, PaymentStarted, PaymentCompleted, PaymentFailed,
OrderCancelled, DeliveryStarted, DeliveryCompleted

## Communications

**Entities**: Network, Router, API, Service, MessageQueue, Database

**Metrics**: latency, throughput, error rate, availability, queue depth,
CPU, memory

**Events**: ServiceStarted, ServiceStopped, ServiceDegraded,
NetworkLatencyIncreased, NetworkFailure, QueueOverloaded,
DatabaseUnavailable

## Emergency Services

**Entities**: FireStation, PoliceStation, EmergencyResponseUnit,
CommandCenter

**Events**: EmergencyCreated, UnitDispatched, UnitArrived,
EmergencyResolved

---

## Common Entity Model (conceptual — do not force into one class)

Id, Type, Name, Location, Status, Health, CreatedAt, UpdatedAt, Version

## Entity States

Healthy, Degraded, Warning, Critical, Offline, Recovering — transitions
governed by domain rules; invalid transitions must be prevented.

## Criticality

Every entity can carry a criticality score (0–1) affecting
prioritization, incident severity, intervention planning, and AI
recommendations. Example reference points: Hospital ≈ 0.98, Shopping Mall
≈ 0.42, Power Plant ≈ 0.95 — these are illustrative starting points, not
fixed values.

## Event Envelope

Every event should support: EventId, CorrelationId, CausationId,
Timestamp, EventType, Version, Source, Payload — sufficient to
reconstruct causal chains.

## Incident Model

Id, Title, Severity, Status, DetectedAt, StartedAt, ResolvedAt,
RootCause, AffectedEntities, Timeline, Interventions, Impact,
LessonsLearned

**Statuses**: Detected, Investigating, Mitigating, Monitoring, Resolved,
Closed

**Severity levels**: Informational, Low, Medium, High, Critical — computed
from factors (affected entity count, criticality, duration, economic
impact, health impact, service availability), never arbitrarily assigned.

## Intervention Model

Id, Name, Description, Preconditions, Actions, Expected effects, Risks,
Cost, Approval requirement

**Lifecycle**: Proposed → Simulated → Reviewed → Approved → Applied →
Measured → Completed (or: Rejected, or: Failed)

## Scenario Model

Id, Name, Description, Seed, InitialConditions, ScheduledEvents,
FailureRules, Duration, Objectives

## Roles (Authentication/Authorization)

- **Viewer** — read-only
- **Engineer** — create scenarios
- **Operator** — run simulations
- **IncidentCommander** — approve interventions
- **Administrator** — manage system

## Resilience Patterns to Demonstrate (each justified by a real induced failure)

Timeout, Retry, Exponential backoff, Circuit breaker, Bulkhead, Fallback,
Idempotency, Dead-letter queue, Backpressure

## Metrics to Track

Simulation events/sec, average processing latency (p50/p95/p99), queue
depth, failed events, active workers, CPU, memory, GC, database latency,
API latency, SignalR connections, AI latency
