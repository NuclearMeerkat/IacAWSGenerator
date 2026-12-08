import json
import os
import boto3
import urllib.parse

sqs = boto3.client('sqs')
queue_url = None

# Environment variable for queue URL

def handler(event, context):
    global queue_url
    if queue_url is None:
        queue_url = os.environ.get('UPLOADS_QUEUE_URL')

    http_method = event.get('httpMethod')
    resource = event.get('resource')
    path_parameters = event.get('pathParameters') or {}
    query_params = event.get('queryStringParameters') or {}

    if resource == "/uploads" and http_method == "POST":
        return post_upload(event)
    elif resource == "/uploads" and http_method == "GET":
        return get_uploads(event)
    elif resource == "/uploads/{id}" and http_method == "GET":
        return get_upload(event, path_parameters.get('id'))
    else:
        return respond(404, {"message": "Not Found"})


def post_upload(event):
    try:
        body = json.loads(event.get('body') or '{}')
        file_name = body.get('fileName')
        content_type = body.get('contentType')
        if not file_name or not content_type:
            return respond(400, {"message": "fileName and contentType are required"})

        message = json.dumps({"fileName": file_name, "contentType": content_type})
        sqs.send_message(QueueUrl=queue_url, MessageBody=message)
        return respond(202, {"message": "Upload queued"})
    except Exception as e:
        return respond(500, {"message": str(e)})


def get_uploads(event):
    # This API Lambda does not query DynamoDB directly, so return 501 Not Implemented
    return respond(501, {"message": "Listing uploads not implemented in API Lambda"})


def get_upload(event, upload_id):
    # This API Lambda does not query DynamoDB directly, so return 501 Not Implemented
    return respond(501, {"message": "Get upload by id not implemented in API Lambda"})


def respond(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body)
    }
