# Phase 1 — Module Specification: SampleShipments

> **Purpose:** This is the requirements document for Phase 2 of the skills audit plan. An AI will use this document — plus the skill files in `.claude/skills/` — to implement the SampleShipments module from scratch. This document is written in business terms only. It does not prescribe base classes, patterns, or implementation details. The skills handle all of that.
>
> **Reference:** See `docs/AI template tuning/skills-audit-plan.md` for the full four-phase audit process.

---

## 1. Domain Context

The SampleShipments module is responsible for the physical fulfillment of customer orders. Once an order has been placed (owned by the SampleOrders module), the shipping team creates a Shipment to track the order from warehouse to the customer's door.

A **Shipment** is the record of a carrier booking — a contract with a specific carrier (UPS, FedEx, USPS, DHL) to transport one or more packages to a destination. A **Package** is the physical box. A shipment can contain one or more packages. Each package gets its own tracking number from the carrier and accumulates its own history of carrier scan events as it moves through the network.

The SampleShipments module does NOT own orders, customers, or products. It knows about orders only through a local read copy cached from the SampleOrders module. It does not call the SampleOrders module directly.

---

## 2. Aggregates and Entities

### 2.1 Shipment (the core aggregate)

A Shipment is created by the shipping team to fulfill a specific order. It has exactly one destination address, one carrier, and one service level. It contains one or more Packages.

**Fields:**

| Field | Description |
|-------|-------------|
| Order reference | Which order this shipment fulfills. Validated against the local order cache. |
| Ship-to name | Full name of the recipient |
| Ship-to address line 1 | Street address |
| Ship-to address line 2 | Apartment, suite, unit (optional) |
| Ship-to city | |
| Ship-to state | Two-letter state code |
| Ship-to postal code | |
| Ship-to country | Two-letter country code (e.g., US) |
| Carrier | The shipping carrier name (e.g., UPS, FedEx, USPS, DHL) |
| Service level | The shipping speed: Ground, TwoDay, Overnight, or Economy |
| Status | Current lifecycle state (see Section 2.3) |
| Estimated delivery date | The carrier's estimated delivery date. Optional at creation, set when dispatched. |
| Cancelled at | Timestamp when the shipment was cancelled, if applicable |

**Notes:**
- The ship-to address is captured at the time the shipment is created and is locked once the shipment moves to `InTransit`. It cannot be changed after that point.
- A shipment is always tied to exactly one order. You cannot create a shipment without a valid order reference.

---

### 2.2 ShipmentPackage (child of Shipment)

A ShipmentPackage is one physical box within the shipment. Most shipments have one package. Large orders may have multiple packages.

**Fields:**

| Field | Description |
|-------|-------------|
| Tracking number | The carrier-assigned tracking number for this specific box (e.g., "1Z999AA10123456784" for UPS). Required before the shipment can be dispatched. |
| Weight | Weight of the package in pounds |
| Length | Length in inches |
| Width | Width in inches |
| Height | Height in inches |
| Declared value | The declared monetary value of the contents, in USD. Optional. |

**Notes:**
- Every package in the shipment must have a tracking number before the shipment can move to `ReadyForPickup`.
- Packages cannot be added or removed once the shipment has moved to `InTransit` or beyond.

---

### 2.3 TrackingEvent (child of ShipmentPackage)

A TrackingEvent is one carrier scan checkpoint in a package's journey. Each time the carrier scans the package — at pickup, at a sorting facility, on the delivery truck — a new TrackingEvent is recorded. These events are never modified after creation.

**Fields:**

| Field | Description |
|-------|-------------|
| Status at time of event | The shipment status this event represents (e.g., InTransit, OutForDelivery, Delivered) |
| Description | Human-readable message from the carrier (e.g., "Package arrived at sort facility") |
| Location city | City where the scan occurred (optional) |
| Location state | State where the scan occurred (optional) |
| Location country | Country where the scan occurred (optional) |
| Occurred at | The timestamp when this event physically happened, as reported by the carrier |

**Notes:**
- TrackingEvents are append-only. You can add new events but you never edit or delete existing ones.
- A package accumulates events over time as it moves through the carrier network.

---

### 2.4 Shipment Status Lifecycle

The shipment moves through the following states:

```
Created
  → ReadyForPickup    (all packages have tracking numbers; carrier has been notified)
  → InTransit         (carrier has taken physical possession; address now locked)
  → OutForDelivery    (package is on the delivery vehicle)
  → Delivered         (confirmed delivered to recipient) [TERMINAL]

From InTransit or OutForDelivery:
  → AttemptedDelivery (carrier tried but recipient was unavailable; can retry)
  → Failed            (delivery is not recoverable — lost, refused, undeliverable) [TERMINAL]

From Created or ReadyForPickup only:
  → Cancelled         [TERMINAL — cannot cancel after InTransit]
```

**Business rules governing status transitions:**

1. A shipment cannot move from `Created` to `ReadyForPickup` unless it has at least one package and every package has a tracking number.
2. A shipment cannot be cancelled once it has reached `InTransit` or beyond — it is in the carrier's hands.
3. `Delivered`, `Failed`, and `Cancelled` are terminal states. No further transitions are permitted.
4. `AttemptedDelivery` is not terminal — it can transition to `OutForDelivery` (carrier retries) or to `Failed` (no retry possible).
5. Only one active (non-cancelled) shipment may exist per order at a time.

---

## 3. Endpoints

The following API endpoints must be implemented. All endpoints are under `/api/v1/shipments`.

### 3.1 Create Shipment

**`POST /shipments`**

Creates a new shipment for an order. The order must exist in the local order cache. If a non-cancelled shipment already exists for that order, the request is rejected.

**Request body:**
- Order ID (required)
- Carrier (required)
- Service level (required)
- Ship-to name (required)
- Ship-to address line 1 (required)
- Ship-to address line 2 (optional)
- Ship-to city (required)
- Ship-to state (required)
- Ship-to postal code (required)
- Ship-to country (required, default US)
- Estimated delivery date (optional)

**Response:** The ID of the created shipment. HTTP 201 Created.

**Errors:**
- Order not found in local cache → 404
- Order already has an active shipment → 409
- Validation failure (missing required fields) → 400

---

### 3.2 Get Shipment

**`GET /shipments/{id}`**

Returns full shipment details including all packages and their tracking event history.

**Response includes:**
- All shipment fields
- Packages array, each with:
  - Package fields
  - TrackingEvents array (ordered by occurred-at, ascending)
- Status, dates

**Errors:**
- Shipment not found → 404

---

### 3.3 List Shipments

**`GET /shipments`**

Returns a list of shipments. Supports filtering.

**Query parameters:**
- `orderId` — filter to shipments for a specific order (optional)
- `status` — filter to shipments in a specific status (optional)

**Response:** Array of shipment summaries. Does not include full package and tracking detail (that's the Get endpoint).

---

### 3.4 Add Package to Shipment

**`POST /shipments/{id}/packages`**

Adds a physical package (box) to an existing shipment.

**Request body:**
- Tracking number (required)
- Weight in pounds (required)
- Length in inches (required)
- Width in inches (required)
- Height in inches (required)
- Declared value in USD (optional)

**Response:** HTTP 200 OK.

**Errors:**
- Shipment not found → 404
- Shipment status is InTransit or beyond (packages locked) → 409
- Shipment is cancelled → 409

---

### 3.5 Update Shipment Status

**`PUT /shipments/{id}/status`**

Advances the shipment to a new status. The caller provides the target status and any supporting data for that transition.

**Request body:**
- New status (required)
- Tracking event description (optional — logged as a tracking event on all packages when status changes)
- Occurred at timestamp (optional — defaults to now)
- Estimated delivery date (optional — can be updated when transitioning to InTransit)

**Response:** HTTP 200 OK.

**Errors:**
- Shipment not found → 404
- Transition not permitted from current status → 409
- Missing required tracking numbers (when moving to ReadyForPickup) → 409
- Shipment already in terminal state → 409

---

### 3.6 Cancel Shipment

**`DELETE /shipments/{id}`**

Cancels the shipment. Only allowed when the shipment is in `Created` or `ReadyForPickup` status.

**Response:** HTTP 200 OK.

**Errors:**
- Shipment not found → 404
- Shipment is already in `InTransit` or beyond → 409
- Shipment is already cancelled → 409

---

## 4. Integration Events Emitted

This module publishes two integration events. Both are process triggers — they carry minimal data and signal the SampleOrders module that something meaningful has happened so it can update its own state.

### 4.1 ShipmentDispatched

**When it fires:** When the shipment status transitions to `InTransit`. This is the moment the carrier has physical possession of the packages.

**Why it matters:** The SampleOrders module listens to this event to mark the corresponding order as "in transit" so customers can see their order has shipped.

**Data it carries:**
- Shipment ID
- Order ID
- Carrier name
- Tracking numbers (one per package)
- Estimated delivery date (if known)
- Dispatched at timestamp

---

### 4.2 ShipmentDelivered

**When it fires:** When the shipment status transitions to `Delivered`.

**Why it matters:** The SampleOrders module listens to this event to mark the corresponding order as complete.

**Data it carries:**
- Shipment ID
- Order ID
- Delivered at timestamp

---

## 5. Integration Events Received (Cache Projections)

This module consumes one integration event from SampleOrders to maintain a local read copy of order data.

### 5.1 OrderPlaced (from SampleOrders)

**Why this module needs it:** Before creating a shipment, this module validates that the referenced order exists. It also uses the order data to pre-populate default values. This module cannot call SampleOrders directly — it must use a local cache.

**What to cache:**
- Order ID (the primary lookup key)
- Customer ID
- Order status
- Delivery address (name, line1, line2, city, state, postal code, country)
- Ordered at timestamp

**Cache behavior:** Upsert on every received event. If an order is updated in SampleOrders and a new event is published, the local cache should reflect the latest state.

---

## 6. Out of Scope

The following are explicitly NOT part of this module and must not be implemented:

- Return or reverse shipments
- Multi-origin shipments (one shipment from multiple warehouse locations)
- Carrier API integration — tracking numbers are entered manually by the shipping team
- Rate shopping or shipping cost calculation
- Label generation or printing
- Customs declarations or international shipment restrictions
- Payment or billing for shipping costs
- Inventory deduction or warehouse slot management
- Partial fulfillment (one order → multiple shipments)
