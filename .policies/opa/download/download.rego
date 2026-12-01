package download

import rego.v1

import data.download.altinn

expected_issuer := "https://test.ansattporten.no"

# The Ansattporten client shared by the calling app and this API.
expected_audience := "f681a685-c295-4bb8-a020-a52982a5344a"

# Applications permitted to call this API (matched against the `client_id` claim).
allowed_clients := {expected_audience}

# Altinn main resource granted at Ansattporten login.
altinn_main_resource := "urn:altinn:resource:kv-geonorge"

# Main resource with sub resource attributes, checked against the Altinn PDP.
pdp_resource := {
	"resourceId": "kv-geonorge",
	"action": "download",
	"resourceAttributes": [{"type": "urn:kv:geonorge", "id": "dataset"}],
}

# METADATA
# description: Lets the backend tell an invalid token (401) from a denied order (403) in one query.
# entrypoint: true
decision := {
	"valid_token": valid_token,
	"can_order": can_order,
	"role_sufficient": role_sufficient,
	"pid": pid,
}

default can_order := false

can_order if count(permitted_org_numbers) > 0

# Organisations on whose behalf the user may perform `pdp_resource`.
permitted_org_numbers contains org if {
	valid_token
	some org in altinn.org_numbers(claims, altinn_main_resource)
	request := object.union(pdp_resource, {"pid": claims.pid, "customerOrganizationNumber": org})
	altinn.pdp_permit(request, claims.acr)
}

# Subject of a valid token, null otherwise.
default pid := null

pid := claims.pid if valid_token

# METADATA
# entrypoint: true
default valid_token := false

valid_token if {
	claims.iss == expected_issuer
	audience_valid
	claims.client_id in allowed_clients
	not_expired
}

not_expired if time.now_ns() < claims.exp * 1000000000

# `aud` may be a single string or a list.
audience_valid if claims.aud == expected_audience

audience_valid if {
	is_array(claims.aud)
	expected_audience in claims.aud
}

# The signature, issuer, audience and expiry of the Ansattporten access token are validated by
# ztoperator before the request reaches the API, so the payload is only decoded here.
# The claim checks in `valid_token` are a safeguard, not a substitute for that validation.
claims := payload if {
	is_string(input.token)
	input.token != ""
	[_, payload, _] := io.jwt.decode(input.token)
}

default role_sufficient := false

# Every required entry either has no `role` (missing, null or empty) or lists "nd.filnedlasting".
role_sufficient if {
	input.requiredRoles != null
	every _, required in input.requiredRoles {
		role_allows_download(required)
	}
}

role_allows_download(required) if object.get(required, "role", null) == null

# The backend sends an empty list for datasets without a required role.
role_allows_download(required) if required.role == []

role_allows_download(required) if "nd.filnedlasting" in required.role
