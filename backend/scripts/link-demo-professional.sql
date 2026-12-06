\set ON_ERROR_STOP on

BEGIN;

SELECT set_config('puntomed.demo_email', :'professional_email', true) AS demo_email,
       set_config('puntomed.demo_profile_id', :'professional_id', true) AS demo_profile_id
\gset

DO $$
DECLARE
    profile_id uuid := current_setting('puntomed.demo_profile_id')::uuid;
    account_id uuid;
    current_user_id uuid;
BEGIN
    IF current_database() <> 'puntomed_dev' OR current_user <> 'puntomed_dev' OR inet_server_addr() IS NOT NULL THEN
        RAISE EXCEPTION 'Ejecutá el script mediante el contenedor PostgreSQL local de PuntoMed.';
    END IF;

    SELECT u."Id" INTO account_id
    FROM identity."AspNetUsers" u
    JOIN identity."AspNetUserRoles" ur ON ur."UserId" = u."Id"
    JOIN identity."AspNetRoles" r ON r."Id" = ur."RoleId"
    WHERE u."NormalizedEmail" = upper(current_setting('puntomed.demo_email'))
      AND u."IsActive"
      AND r."Name" = 'Professional'
      AND NOT EXISTS (
          SELECT 1 FROM identity."AspNetUserRoles" other_role
          WHERE other_role."UserId" = u."Id" AND other_role."RoleId" <> ur."RoleId"
      );
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Aprovisioná una cuenta activa con el único rol Professional antes de vincularla.';
    END IF;

    SELECT p."UserId" INTO current_user_id
    FROM professionals.professionals p
    WHERE p."Id" = profile_id AND p."IsActive"
    FOR UPDATE;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'El perfil profesional indicado no existe o está inactivo.';
    END IF;

    IF current_user_id = account_id THEN
        RAISE NOTICE 'La cuenta ya está vinculada a este perfil.';
        RETURN;
    END IF;
    IF EXISTS (SELECT 1 FROM identity."AspNetUsers" WHERE "Id" = current_user_id) THEN
        RAISE EXCEPTION 'El perfil ya pertenece a otra cuenta de Identity.';
    END IF;
    IF EXISTS (SELECT 1 FROM professionals.professionals WHERE "UserId" = account_id) THEN
        RAISE EXCEPTION 'La cuenta ya está vinculada a otro perfil profesional.';
    END IF;

    UPDATE professionals.professionals SET "UserId" = account_id WHERE "Id" = profile_id;
    RAISE NOTICE 'Cuenta Professional vinculada al perfil.';
END $$;

COMMIT;
