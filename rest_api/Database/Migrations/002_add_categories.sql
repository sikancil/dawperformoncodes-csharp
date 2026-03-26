-- Migration: Add categories table and category column to products
CREATE TABLE IF NOT EXISTS categories (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL UNIQUE,
    description TEXT,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

-- Add category column to products table
ALTER TABLE products ADD COLUMN category_id TEXT;

-- Add foreign key constraint (SQLite syntax for adding FK to existing table requires recreating table)
-- For now, we'll skip the FK constraint for simplicity
