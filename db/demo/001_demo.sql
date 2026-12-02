-- PathLens demo database: the checkout app's tables (Baseline §6, Guidelines §14, §17).
-- Runs once on an empty database. No EF migrations.

BEGIN;

-- Per-statement averages, used only to check the database-time spike, never as a value for one call
-- (Baseline §4.2). The server must also load it with shared_preload_libraries (see README.md, V7, V15).
CREATE EXTENSION IF NOT EXISTS pg_stat_statements;

CREATE TABLE products (
    id    integer       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name  text          NOT NULL UNIQUE,
    price numeric(10,2) NOT NULL CHECK (price >= 0)
);

-- POST /checkout runs exactly two statements: SELECT the product, then INSERT one row here.
CREATE TABLE orders (
    id         bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    product_id integer       NOT NULL REFERENCES products (id),
    quantity   integer       NOT NULL CHECK (quantity > 0),
    unit_price numeric(10,2) NOT NULL CHECK (unit_price >= 0),
    created_at timestamptz   NOT NULL DEFAULT now()
);

INSERT INTO products (name, price) VALUES
    ('Keyboard', 49.99),
    ('Mouse', 19.99),
    ('Monitor', 189.00),
    ('Headset', 59.50),
    ('USB cable', 4.99);

COMMIT;
