# Crystal message administration

The backend exposes message editing through its authenticated Swagger operations. See [the API contract](api.md) for inputs and responses.

Use a platform administrator account for the write operations. In Swagger, obtain the current variants with GET `/api/v1/crystal-messages`, then choose a POST, PUT, or DELETE operation under the `/api/v1/admin/crystal-messages` route. Record a variant's ID from the result to edit or remove that row.

If the dashboard adds a Crystal Messages section, use a table with Event, English, Arabic, and edit/delete actions. Show the Add action to platform administrators alongside the table. Both the Add and Edit forms use a supported event dropdown and an English and Arabic text area. Use right-to-left direction on the Arabic input. Validate both text fields against the limits and show the supported placeholders for the selected event. Refresh the table after a successful mutation.

Show a loading state until the GET completes. An empty list means no messages are configured. Fetch or save failures should show the API error so administrators can retry. Disable the action while its request is pending and confirm which variant will be deleted before sending DELETE.
