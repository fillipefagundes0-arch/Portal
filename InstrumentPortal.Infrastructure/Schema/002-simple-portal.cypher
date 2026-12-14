CREATE CONSTRAINT portal_instrument_id IF NOT EXISTS FOR (n:PortalInstrument) REQUIRE n.id IS UNIQUE;
CREATE CONSTRAINT portal_instrument_tag IF NOT EXISTS FOR (n:PortalInstrument) REQUIRE n.tag IS UNIQUE;
CREATE CONSTRAINT portal_cause_id IF NOT EXISTS FOR (n:PortalCause) REQUIRE n.id IS UNIQUE;
CREATE CONSTRAINT portal_effect_code IF NOT EXISTS FOR (n:PortalEffect) REQUIRE n.code IS UNIQUE;

CREATE CONSTRAINT portal_unit_code IF NOT EXISTS FOR (n:PortalUnit) REQUIRE n.code IS UNIQUE;
