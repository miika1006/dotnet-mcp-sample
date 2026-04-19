CREATE TABLE warehouses (
    id   SERIAL PRIMARY KEY,
    name TEXT NOT NULL,
    city TEXT NOT NULL
);

CREATE TABLE items (
    sku         TEXT PRIMARY KEY,
    name        TEXT NOT NULL,
    description TEXT,
    unit        TEXT NOT NULL
);

CREATE TABLE inventory (
    warehouse_id INT  NOT NULL REFERENCES warehouses(id) ON DELETE CASCADE,
    sku          TEXT NOT NULL REFERENCES items(sku)     ON DELETE CASCADE,
    quantity     INT  NOT NULL CHECK (quantity >= 0),
    PRIMARY KEY (warehouse_id, sku)
);

CREATE TABLE shipments (
    id           SERIAL PRIMARY KEY,
    warehouse_id INT         NOT NULL REFERENCES warehouses(id),
    status       TEXT        NOT NULL CHECK (status IN ('pending','picking','shipped','delivered','cancelled')),
    created_at   TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE shipment_lines (
    shipment_id INT  NOT NULL REFERENCES shipments(id) ON DELETE CASCADE,
    sku         TEXT NOT NULL REFERENCES items(sku),
    quantity    INT  NOT NULL CHECK (quantity > 0),
    PRIMARY KEY (shipment_id, sku)
);

INSERT INTO warehouses (name, city) VALUES
    ('North DC',   'Helsinki'),
    ('South DC',   'Tampere'),
    ('Harbor DC',  'Turku');

INSERT INTO items (sku, name, description, unit) VALUES
    ('SKU-0001', 'Blue Widget',     'Standard blue widget, 10cm',       'pcs'),
    ('SKU-0002', 'Red Widget',      'Standard red widget, 10cm',        'pcs'),
    ('SKU-0003', 'Green Gadget',    'Gadget with extra features',       'pcs'),
    ('SKU-0004', 'Cardboard Box',   '30x30x30 shipping box',            'pcs'),
    ('SKU-0005', 'Packing Tape',    '50m clear tape roll',              'roll'),
    ('SKU-0006', 'Bubble Wrap',     '10m x 50cm protective wrap',       'roll'),
    ('SKU-0007', 'Pallet',          'Standard EUR pallet 1200x800',     'pcs');

INSERT INTO inventory (warehouse_id, sku, quantity) VALUES
    (1, 'SKU-0001', 120),
    (1, 'SKU-0002',  80),
    (1, 'SKU-0004', 500),
    (1, 'SKU-0005',  60),
    (2, 'SKU-0001',  30),
    (2, 'SKU-0003',  15),
    (2, 'SKU-0006',  40),
    (2, 'SKU-0007',  12),
    (3, 'SKU-0002',  95),
    (3, 'SKU-0003',   5),
    (3, 'SKU-0004', 220),
    (3, 'SKU-0007',   8);

INSERT INTO shipments (warehouse_id, status, created_at) VALUES
    (1, 'shipped',   now() - interval '3 days'),
    (1, 'pending',   now() - interval '1 hour'),
    (2, 'picking',   now() - interval '6 hours'),
    (3, 'delivered', now() - interval '10 days'),
    (3, 'cancelled', now() - interval '2 days');

INSERT INTO shipment_lines (shipment_id, sku, quantity) VALUES
    (1, 'SKU-0001', 10),
    (1, 'SKU-0004',  5),
    (2, 'SKU-0002',  4),
    (3, 'SKU-0003',  2),
    (3, 'SKU-0006',  1),
    (4, 'SKU-0007',  3),
    (5, 'SKU-0002',  6);
