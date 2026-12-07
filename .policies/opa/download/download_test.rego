package download_test

import rego.v1

import data.download
import data.download.altinn

valid_claims := {
	"client_id": min(download.allowed_clients),
	"exp": (time.now_ns() / 1000000000) + 300,
	"pid": "15819099887",
	"acr": "high",
	"authorization_details": [{
		"resource": download.altinn_main_resource,
		"authorized_parties": [
			{"orgno": {"authority": "iso6523-actorid-upis", "ID": "0192:314246756"}},
			{"orgno": {"authority": "iso6523-actorid-upis", "ID": "0192:111111111"}},
		],
	}],
}

# The policy does not verify signatures (ztoperator does), so any key will do.
token(claims) := io.jwt.encode_sign({"alg": "HS256", "typ": "JWT"}, claims, {"kty": "oct", "k": "dGVzdC1rZXk"})

valid_token := token(valid_claims)

with_claims(overrides) := token(object.union(valid_claims, overrides))

# PDP permits only the expected request for org 314246756.
mock_pdp(req) := {"status_code": 200, "body": {"permit": permitted}} if {
	req.url == altinn.pdp_url
	permitted := req.body == {
		"pid": "15819099887",
		"resourceId": "kv-geonorge",
		"customerOrganizationNumber": "314246756",
		"action": "download",
		"resourceAttributes": [{"type": "urn:kv:geonorge", "id": "dataset"}],
	}
}

mock_pdp_deny(req) := {"status_code": 200, "body": {"permit": false}} if req.url == altinn.pdp_url

mock_pdp_permit_all(req) := {"status_code": 200, "body": {"permit": true}} if req.url == altinn.pdp_url

test_valid_token if {
	download.valid_token with input as {"token": valid_token}
}

# Note: issuer and audience validation are handled by ztoperator, not OPA.
# The `valid_token` rule only checks that the client_id is in allowed_clients and the token is not expired.

test_token_invalid_wrong_client if {
	not download.valid_token with input as {"token": with_claims({"client_id": "other"})}
}

test_token_invalid_missing_client if {
	not download.valid_token with input as {"token": token(object.remove(valid_claims, {"client_id"}))}
}

test_token_invalid_expired if {
	not download.valid_token with input as {"token": with_claims({"exp": (time.now_ns() / 1000000000) - 1})}
}

test_token_invalid_missing_exp if {
	not download.valid_token with input as {"token": token(object.remove(valid_claims, {"exp"}))}
}

test_token_invalid_malformed if {
	not download.valid_token with input as {"token": "not-a-jwt"}
}

test_token_invalid_missing_token if {
	not download.valid_token with input as {}
}

test_token_invalid_empty_token if {
	not download.valid_token with input as {"token": ""}
}

test_allow_when_pdp_permits if {
	download.can_order with input as {"token": valid_token} with http.send as mock_pdp
}

test_permitted_org_numbers_only_pdp_permitted if {
	orgs := download.permitted_org_numbers with input as {"token": valid_token} with http.send as mock_pdp
	orgs == {"314246756"}
}

test_deny_when_pdp_denies if {
	not download.can_order with input as {"token": valid_token} with http.send as mock_pdp_deny
}

test_deny_when_token_invalid_even_if_pdp_permits if {
	not download.can_order
		with input as {"token": with_claims({"client_id": "other"})}
		with http.send as mock_pdp_permit_all
}

test_decision_valid_and_permitted if {
	download.decision == {
		"valid_token": true,
		"can_order": true,
		"role_sufficient": false,
		"pid": valid_claims.pid,
	}
		with input as {"token": valid_token} with http.send as mock_pdp
}

test_decision_valid_but_denied if {
	download.decision == {
		"valid_token": true,
		"can_order": false,
		"role_sufficient": false,
		"pid": valid_claims.pid,
	}
		with input as {"token": valid_token} with http.send as mock_pdp_deny
}

test_decision_invalid_token if {
	download.decision == {
		"valid_token": false,
		"can_order": false,
		"role_sufficient": false,
		"pid": null,
	}
		with input as {"token": with_claims({"client_id": "other"})} with http.send as mock_pdp_permit_all
}

test_role_sufficient_when_all_have_role_or_null if {
	download.role_sufficient with input as {"requiredRoles": {
		"a": {"role": ["nd.filnedlasting"]},
		"b": {"role": null},
		"c": {},
	}}
}

test_role_sufficient_when_role_is_empty_list if {
	download.role_sufficient with input as {"requiredRoles": {
		"a": {"role": []},
		"b": {"role": ["nd.filnedlasting"]},
	}}
}

test_role_sufficient_with_array_of_requirements if {
	download.role_sufficient with input as {"requiredRoles": [{"role": ["nd.filnedlasting", "other"]}]}
}

test_role_insufficient_when_one_lacks_role if {
	not download.role_sufficient with input as {"requiredRoles": {
		"a": {"role": ["nd.filnedlasting"]},
		"b": {"role": ["other"]},
	}}
}

test_role_insufficient_when_empty_list_and_other_lacks_role if {
	not download.role_sufficient with input as {"requiredRoles": {
		"a": {"role": []},
		"b": {"role": ["other"]},
	}}
}

test_role_insufficient_when_required_roles_missing if {
	not download.role_sufficient with input as {}
}

test_role_insufficient_when_required_roles_null if {
	not download.role_sufficient with input as {"requiredRoles": null}
}

# PDP permits `access` (but not `download`) for org 314246756 and `download` for org 111111111.
mock_pdp_per_org(req) := {"status_code": 200, "body": {"permit": [req.body.customerOrganizationNumber, req.body.action] in permitted_per_org}} if {
	req.url == altinn.pdp_url
}

permitted_per_org := {["314246756", "access"], ["111111111", "download"]}

test_permissions_per_org_and_sub_resource if {
	result := download.permissions with input as {"token": valid_token} with http.send as mock_pdp_per_org
	result.valid_token
	result.pid == valid_claims.pid
	result.organizations == {
		"314246756": {"dataset": {"access"}},
		"111111111": {"dataset": {"download"}},
	}
}

test_permissions_omits_denied_organisations if {
	result := download.permissions with input as {"token": valid_token} with http.send as mock_pdp
	result.organizations == {"314246756": {"dataset": {"download"}}}
}

test_permissions_empty_when_denied if {
	result := download.permissions with input as {"token": valid_token} with http.send as mock_pdp_deny
	result.organizations == {}
}

test_permissions_empty_when_token_invalid if {
	result := download.permissions with input as {"token": with_claims({"client_id": "other"})} with http.send as mock_pdp_permit_all
	result == {"valid_token": false, "pid": null, "organizations": {}}
}
