import { request } from '@/utils/request';
import { CLOUD_BASE } from './cloud';
import { UpdateLogResponseModel } from '@/api/mslapi/model/updateLog';

export async function getMaioKcUpdateLog() {
  return await request.get<UpdateLogResponseModel>({
    url: '/query/changelogs?software=MaioKc',
    baseURL: CLOUD_BASE.v3,
  });
}
