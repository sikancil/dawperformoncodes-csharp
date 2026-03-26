-- Seeder: 50 products in 5 categories
-- Categories: Electronics, Office, Accessories, Furniture, Software

INSERT OR IGNORE INTO products (id, name, description, price, stock) VALUES
-- Electronics (12 products)
('550e8400-0001-0001-0000-000000000001', 'Laptop Pro 15"', 'High-performance laptop with M3 chip, 16GB RAM, 512GB SSD', 2499.99, 25),
('550e8400-0001-0001-0000-000000000002', 'Wireless Mouse', 'Ergonomic wireless mouse with precision tracking', 29.99, 200),
('550e8400-0001-0001-0000-000000000003', 'Mechanical Keyboard', 'RGB backlit mechanical keyboard, Cherry MX switches', 149.99, 100),
('550e8400-0001-0001-0000-000000000004', 'USB-C Hub', '7-port USB-C hub with power delivery', 49.99, 150),
('550e8400-0001-0001-0000-000000000005', '4K Monitor', '27-inch IPS display, HDR10, 60Hz', 399.99, 40),
('550e8400-0001-0001-0000-000000000006', 'Webcam HD', '1080p webcam with auto-focus and noise cancellation', 79.99, 80),
('550e8400-0001-0001-0000-000000000007', 'Wireless Headset', 'Over-ear headset with ANC, 20hr battery', 199.99, 60),
('550e8400-0001-0001-0000-000000000008', 'Portable SSD 1TB', 'USB-C portable SSD, 1050MB/s read speed', 119.99, 120),
('550e8400-0001-0001-0000-000000000009', 'Graphics Tablet', 'Drawing tablet with 4096 pressure levels', 299.99, 45),
('550e8400-0001-0001-0000-000000000010', 'Bluetooth Speaker', 'Portable speaker with 360° sound, 12hr battery', 89.99, 90),
('550e8400-0001-0001-0000-000000000011', 'Laptop Sleeve', 'Water-resistant sleeve for 15-16 inch laptops', 24.99, 200),
('550e8400-0001-0001-0000-000000000012', 'Docking Station', 'Dual-monitor USB-C docking station with 100W power', 179.99, 35),

-- Office Supplies (10 products)
('550e8400-0002-0002-0000-000000000001', 'Desk Lamp LED', 'Adjustable LED desk lamp with 5 brightness levels', 39.99, 180),
('550e8400-0002-0002-0000-000000000002', 'Ergonomic Chair', 'Mesh office chair with lumbar support', 399.99, 50),
('550e8400-0002-0002-0000-000000000003', 'Standing Desk', 'Electric height-adjustable desk, 48x30 inch surface', 599.99, 20),
('550e8400-0002-0002-0000-000000000004', 'File Cabinet', '3-drawer legal/letter file cabinet, lockable', 149.99, 75),
('550e8400-0002-0002-0000-000000000005', 'Whiteboard', '4x3 foot melamine whiteboard, aluminum frame', 89.99, 40),
('550e8400-0002-0002-0000-000000000006', 'Desk Organizer', 'Adjustable desk organizer with 5 compartments', 19.99, 250),
('550e8400-0002-0002-0000-000000000007', 'Paper Clips Box', 'Magnetic paper clips holder, 1000 clips capacity', 8.99, 300),
('550e8400-0002-0002-0000-000000000008', 'Stapler', 'Heavy-duty stapler, 25 sheet capacity', 14.99, 150),
('550e8400-0002-0002-0000-000000000009', 'Binder Set', 'Set of 6 binders, 1.5 inch spine, assorted colors', 24.99, 100),
('550e8400-0002-0002-0000-000000000010', 'Calculator', 'Desktop calculator with 12-digit display', 15.99, 120),

-- Accessories (10 products)
('550e8400-0003-0003-0000-000000000001', 'Laptop Bag', '15.6 inch laptop bag with padded compartment', 49.99, 80),
('550e8400-0003-0003-0000-000000000002', 'Screen Cleaner Kit', 'LCD screen cleaning solution with microfiber cloth', 12.99, 400),
('550e8400-0003-0003-0000-000000000003', 'Cable Management Sleeve', 'Cable organizer sleeve, 5 feet length', 9.99, 250),
('550e8400-0003-0003-0000-000000000004', 'Laptop Stand', 'Aluminum laptop stand, adjustable height', 34.99, 95),
('550e8400-0003-0003-0000-000000000005', 'Privacy Filter', 'Privacy screen filter for 15.6 inch laptops', 44.99, 60),
('550e8400-0003-0003-0000-000000000006', 'Webcam Cover', 'Slide-to-open webcam cover, adhesive mount', 7.99, 350),
('550e8400-0003-0003-0000-000000000007', 'USB-C Cable 6ft', 'Braided USB-C charging cable, 6 feet', 12.99, 500),
('550e8400-0003-0003-0000-000000000008', 'HDMI Cable 6ft', 'High-speed HDMI 2.1 cable, 6 feet', 9.99, 300),
('550e8400-0003-0003-0000-000000000009', 'Ethernet Cable 10ft', 'Cat6 ethernet cable, 10 feet', 11.99, 200),
('550e8400-0003-0003-0000-000000000010', 'Power Strip 6-Outlet', 'Surge protector power strip, 6 outlets, 6ft cord', 29.99, 85),

-- Furniture (9 products)
('550e8400-0004-0004-0000-000000000001', 'Bookshelf', '5-tier wooden bookshelf, 72 inch height', 149.99, 30),
('550e8400-0004-0004-0000-000000000002', 'Filing Cabinet', '4-drawer vertical filing cabinet, lockable', 199.99, 40),
('550e8400-0004-0004-0000-000000000003', 'Office Chair Plus', 'Executive chair with headrest and armrests', 549.99, 25),
('550e8400-0004-0004-0000-000000000004', 'Conference Table', 'Oval conference table, seats 8, walnut finish', 899.99, 8),
('550e8400-0004-0004-0000-000000000005', 'Credenza', '64-inch credenza with storage, modern design', 449.99, 15),
('550e8400-0004-0004-0000-000000000006', 'Side Table', 'Wooden side table with drawer, 20x20 inch', 79.99, 60),
('550e8400-0004-0004-0000-000000000007', 'Wastebin', 'Modern trash can with foot pedal, 13 gallon', 45.99, 100),
('550e8400-0004-0004-0000-000000000008', 'Desk Pad', 'Premium desk pad, 35x24 inch, faux leather', 24.99, 180),
('550e8400-0004-0004-0000-000000000009', 'Cord Organizer', 'Desktop cord manager, 6 slots with adhesive mount', 16.99, 110),

-- Software (9 products)
('550e8400-0005-0005-0000-000000000001', 'Antivirus License', '1-year subscription for premium antivirus software', 49.99, 999),
('550e8400-0005-0005-0000-000000000002', 'Office Suite', 'Productivity suite license, 1-year subscription', 149.99, 500),
('550e8400-0005-0005-0000-000000000003', 'Cloud Storage 1TB', 'Cloud storage subscription, 1TB space', 69.99, 1000),
('550e8400-0005-0005-0000-000000000004', 'Video Editing Software', 'Professional video editing software license', 199.99, 250),
('550e8400-0005-0005-0000-000000000005', 'Accounting Software', 'Small business accounting software, 1-year license', 299.99, 100),
('550e8400-0005-0005-0000-000000000006', 'Project Management', 'Team collaboration software, 25 users, 1 year', 499.99, 50),
('550e8400-0005-0005-0000-000000000007', 'Design Suite', 'Graphic design software license, professional edition', 599.99, 30),
('550e8400-0005-0005-0000-000000000008', 'Database Software', 'Database management software, enterprise license', 899.99, 15),
('550e8400-0005-0005-0000-000000000009', 'Security Suite', 'Comprehensive security software bundle, 5 devices, 1 year', 129.99, 200);
